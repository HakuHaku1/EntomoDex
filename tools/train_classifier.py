from __future__ import annotations

import argparse
import csv
import hashlib
import json
import random
import time
import urllib.parse
import urllib.request
from pathlib import Path

import torch
from PIL import Image, UnidentifiedImageError
from torch import nn
from torch.utils.data import DataLoader
from torchvision import datasets, models, transforms
import onnxruntime as ort

ROOT = Path(__file__).resolve().parents[1]
SPECIES_FILE = ROOT / "GagambaDex" / "Resources" / "Raw" / "species.json"
DATA_ROOT = ROOT / "training-data"
OUTPUT_ROOT = ROOT / "GagambaDex" / "Resources" / "Raw"
LICENSES = {"cc0", "cc-by"}
IMAGE_SIZE = 224
MAX_IMAGES_PER_CLASS = 36
MIN_TRAIN_IMAGES = 24
MIN_VALIDATION_IMAGES = 6


def request_json(url: str) -> dict:
    request = urllib.request.Request(
        url,
        headers={"User-Agent": "GagambaDex-Local-Classifier-Training/1.0"},
    )
    with urllib.request.urlopen(request, timeout=30) as response:
        return json.load(response)


def image_url(photo: dict) -> str:
    return photo["url"].replace("/square.", "/medium.")


def deterministic_split(photo_id: int) -> str:
    digest = hashlib.sha1(str(photo_id).encode("ascii")).digest()
    return "validation" if digest[0] % 5 == 0 else "train"


def download_open_images(only_new_classes: bool = False) -> None:
    with SPECIES_FILE.open(encoding="utf-8") as source:
        species = json.load(source)

    attribution_path = DATA_ROOT / "inat-attribution.csv"
    known_photo_ids: set[str] = set()
    if attribution_path.exists():
        with attribution_path.open(encoding="utf-8", newline="") as source:
            known_photo_ids = {row["photo_id"] for row in csv.DictReader(source)}

    attribution_path.parent.mkdir(parents=True, exist_ok=True)
    write_header = not attribution_path.exists() or attribution_path.stat().st_size == 0
    with attribution_path.open("a", encoding="utf-8", newline="") as attribution_file:
        writer = csv.DictWriter(
            attribution_file,
            fieldnames=[
                "photo_id", "observation_id", "species_label", "license",
                "attribution", "observation_url", "image_url",
            ],
        )
        if write_header:
            writer.writeheader()

        for item in species:
            if item.get("order", "").casefold() == "decapoda":
                print(f"Skipping non-insect {item['label']} ({item['order']}).")
                continue

            class_dir = DATA_ROOT / "train" / item["label"]
            validation_dir = DATA_ROOT / "validation" / item["label"]
            existing = len(list(class_dir.glob("*"))) + len(list(validation_dir.glob("*")))
            if existing >= MAX_IMAGES_PER_CLASS or (only_new_classes and existing > 0):
                continue

            downloaded = 0
            for page in range(1, 4):
                query = {
                    "quality_grade": "research",
                    "photo_license": ",".join(sorted(LICENSES)),
                    "photos": "true",
                    "per_page": 200,
                    "page": page,
                    "order_by": "created_at",
                    "order": "desc",
                }
                taxon_id = item.get("iNaturalistTaxonId")
                if taxon_id:
                    query["taxon_id"] = str(taxon_id)
                else:
                    query["taxon_name"] = item["scientificName"]
                parameters = urllib.parse.urlencode(query)
                try:
                    observations = request_json(
                        "https://api.inaturalist.org/v1/observations?" + parameters
                    ).get("results", [])
                except Exception as error:
                    print(f"Could not query {item['label']}: {error}")
                    break

                if not observations:
                    break

                for observation in observations:
                    photos = observation.get("photos") or []
                    if not photos:
                        continue
                    photo = photos[0]
                    license_code = photo.get("license_code")
                    photo_id = str(photo.get("id", ""))
                    if license_code not in LICENSES or not photo_id or photo_id in known_photo_ids:
                        continue

                    destination_dir = DATA_ROOT / deterministic_split(int(photo_id)) / item["label"]
                    destination_dir.mkdir(parents=True, exist_ok=True)
                    destination = destination_dir / f"inat_{observation['id']}_{photo_id}.jpg"
                    source_url = image_url(photo)
                    try:
                        request = urllib.request.Request(
                            source_url,
                            headers={"User-Agent": "GagambaDex-Local-Classifier-Training/1.0"},
                        )
                        with urllib.request.urlopen(request, timeout=30) as response:
                            image_data = response.read()
                        with destination.open("wb") as image_file:
                            image_file.write(image_data)
                        with Image.open(destination) as image:
                            image.verify()
                    except (OSError, UnidentifiedImageError, urllib.error.URLError) as error:
                        destination.unlink(missing_ok=True)
                        print(f"Skipping unavailable photo {photo_id}: {error}")
                        continue

                    known_photo_ids.add(photo_id)
                    writer.writerow({
                        "photo_id": photo_id,
                        "observation_id": observation["id"],
                        "species_label": item["label"],
                        "license": license_code,
                        "attribution": photo.get("attribution", ""),
                        "observation_url": f"https://www.inaturalist.org/observations/{observation['id']}",
                        "image_url": source_url,
                    })
                    attribution_file.flush()
                    downloaded += 1
                    if existing + downloaded >= MAX_IMAGES_PER_CLASS:
                        break

                if existing + downloaded >= MAX_IMAGES_PER_CLASS:
                    break
                time.sleep(1.1)

            print(f"{item['label']}: downloaded {downloaded} open images.")
            time.sleep(1.1)

    rebalance_open_data()


def rebalance_open_data() -> None:
    class_names = {
        path.parent.name
        for split in ("train", "validation")
        for path in (DATA_ROOT / split).glob("*/*")
        if path.is_file() and path.name.startswith("inat_")
    }
    for class_name in sorted(class_names):
        images = sorted(
            path
            for split in ("train", "validation")
            for path in (DATA_ROOT / split / class_name).glob("inat_*")
            if path.is_file()
        )
        validation_count = max(1, round(len(images) * 0.2))
        validation_names = {path.name for path in images[:validation_count]}
        for image in images:
            split = "validation" if image.name in validation_names else "train"
            destination = DATA_ROOT / split / class_name / image.name
            if image != destination:
                destination.parent.mkdir(parents=True, exist_ok=True)
                image.replace(destination)


def build_model(class_count: int) -> nn.Module:
    model = models.resnet18(weights=models.ResNet18_Weights.DEFAULT)
    model.fc = nn.Linear(model.fc.in_features, class_count)
    return model


def center_square(image: Image.Image) -> Image.Image:
    width, height = image.size
    side = min(width, height)
    left = (width - side) // 2
    top = (height - side) // 2
    return image.crop((left, top, left + side, top + side))


def load_datasets() -> tuple[datasets.ImageFolder, datasets.ImageFolder, list[str]]:
    train_dir = DATA_ROOT / "train"
    validation_dir = DATA_ROOT / "validation"
    train_transform = transforms.Compose([
        transforms.RandomResizedCrop(IMAGE_SIZE, scale=(0.7, 1.0), ratio=(0.85, 1.15)),
        transforms.RandomHorizontalFlip(),
        transforms.ColorJitter(brightness=0.15, contrast=0.15, saturation=0.1),
        transforms.ToTensor(),
        transforms.Normalize(mean=(0.485, 0.456, 0.406), std=(0.229, 0.224, 0.225)),
    ])
    validation_transform = transforms.Compose([
        transforms.Lambda(center_square),
        transforms.Resize((IMAGE_SIZE, IMAGE_SIZE)),
        transforms.ToTensor(),
        transforms.Normalize(mean=(0.485, 0.456, 0.406), std=(0.229, 0.224, 0.225)),
    ])

    train_data = datasets.ImageFolder(train_dir, transform=train_transform, allow_empty=True)
    validation_data = datasets.ImageFolder(validation_dir, transform=validation_transform, allow_empty=True)
    class_names = sorted(set(train_data.classes) | set(validation_data.classes))
    train_counts = {name: 0 for name in class_names}
    validation_counts = {name: 0 for name in class_names}
    for _, class_index in train_data.samples:
        train_counts[train_data.classes[class_index]] += 1
    for _, class_index in validation_data.samples:
        validation_counts[validation_data.classes[class_index]] += 1

    supported = [
        name for name in class_names
        if train_counts[name] >= MIN_TRAIN_IMAGES
        and validation_counts[name] >= MIN_VALIDATION_IMAGES
    ]
    excluded = [name for name in class_names if name not in supported]
    if excluded:
        print("Skipping classes without enough train/validation images:", ", ".join(excluded))

    if len(supported) < 2:
        raise ValueError(
            "At least two species need 24 training images and 6 validation images each. "
            "Add photos under training-data/train/<species-label> and "
            "training-data/validation/<species-label>."
        )

    new_indices = {name: index for index, name in enumerate(supported)}
    for dataset in (train_data, validation_data):
        dataset.samples = [
            (path, new_indices[dataset.classes[class_index]])
            for path, class_index in dataset.samples
            if dataset.classes[class_index] in new_indices
        ]
        dataset.targets = [class_index for _, class_index in dataset.samples]
        dataset.classes = supported
        dataset.class_to_idx = new_indices
    return train_data, validation_data, supported


def evaluate_onnx(model_path: Path, validation_loader: DataLoader, label_count: int) -> float:
    session = ort.InferenceSession(str(model_path), providers=["CPUExecutionProvider"])
    input_name = session.get_inputs()[0].name
    output_name = session.get_outputs()[0].name
    correct = 0
    total = 0
    for images, targets in validation_loader:
        for index in range(images.size(0)):
            outputs = session.run(
                [output_name],
                {input_name: images[index:index + 1].numpy()},
            )[0]
            if outputs.shape != (1, label_count):
                raise RuntimeError("The exported ONNX output shape does not match the label count.")
            output_tensor = torch.from_numpy(outputs)
            if not torch.isfinite(output_tensor).all():
                raise RuntimeError("The exported ONNX model returned a non-finite score.")
            correct += int(outputs[0].argmax() == targets[index].item())
            total += 1
    return correct / total if total else 0.0


def train(epochs: int, output_dir: Path) -> None:
    torch.manual_seed(42)
    random.seed(42)
    torch.set_num_threads(max(1, min(8, torch.get_num_threads())))
    train_data, validation_data, labels = load_datasets()
    train_loader = DataLoader(train_data, batch_size=32, shuffle=True, num_workers=0)
    validation_loader = DataLoader(validation_data, batch_size=32, shuffle=False, num_workers=0)
    device = torch.device("cuda" if torch.cuda.is_available() else "cpu")
    print(f"Training {len(labels)} classes on {device}.")

    model = build_model(len(labels)).to(device)
    criterion = nn.CrossEntropyLoss()
    optimizer = torch.optim.AdamW([
        {"params": [parameter for name, parameter in model.named_parameters() if not name.startswith("fc.")], "lr": 0.0001},
        {"params": model.fc.parameters(), "lr": 0.001},
    ], weight_decay=0.0001)
    best_accuracy = -1.0
    best_state: dict[str, torch.Tensor] | None = None

    for epoch in range(epochs):
        model.train()
        total_loss = 0.0
        for images, targets in train_loader:
            images, targets = images.to(device), targets.to(device)
            optimizer.zero_grad(set_to_none=True)
            logits = model(images)
            loss = criterion(logits, targets)
            loss.backward()
            optimizer.step()
            total_loss += loss.item() * images.size(0)

        model.eval()
        correct = 0
        total = 0
        with torch.no_grad():
            for images, targets in validation_loader:
                logits = model(images.to(device))
                correct += (logits.argmax(dim=1).cpu() == targets).sum().item()
                total += targets.size(0)
        accuracy = correct / total if total else 0.0
        print(
            f"Epoch {epoch + 1}/{epochs}: "
            f"loss={total_loss / len(train_data):.4f}, validation_accuracy={accuracy:.3f}"
        )
        if accuracy > best_accuracy:
            best_accuracy = accuracy
            best_state = {key: value.detach().cpu().clone() for key, value in model.state_dict().items()}

    if best_state is None:
        raise RuntimeError("Training did not produce a model checkpoint.")

    model.load_state_dict(best_state)
    model.eval()
    output_dir.mkdir(parents=True, exist_ok=True)
    onnx_path = output_dir / "insect_classifier.onnx"
    torch.onnx.export(
        model.cpu(),
        torch.zeros(1, 3, IMAGE_SIZE, IMAGE_SIZE),
        onnx_path,
        input_names=["input"],
        output_names=["logits"],
        opset_version=17,
        dynamo=False,
    )

    import onnx
    onnx_model = onnx.load(onnx_path)
    onnx.checker.check_model(onnx_model)
    onnx_accuracy = evaluate_onnx(onnx_path, validation_loader, len(labels))
    (output_dir / "species_labels.txt").write_text("\n".join(labels) + "\n", encoding="utf-8")
    metrics = {
        "architecture": "ResNet-18 fine-tuned from torchvision ImageNet-1K weights",
        "training_data": "iNaturalist research-grade observations with CC0 or CC BY photos, plus local training-data images",
        "image_size": IMAGE_SIZE,
        "classes": labels,
        "train_images": len(train_data),
        "validation_images": len(validation_data),
        "best_validation_accuracy": best_accuracy,
        "onnx_validation_accuracy": onnx_accuracy,
        "epochs": epochs,
        "device": str(device),
        "attribution_file": str((DATA_ROOT / "inat-attribution.csv").relative_to(ROOT)),
    }
    metrics_path = DATA_ROOT / "classifier_training_metrics.json"
    metrics_path.write_text(json.dumps(metrics, indent=2) + "\n", encoding="utf-8")
    print(
        f"Exported {onnx_path} (PyTorch validation accuracy {best_accuracy:.3f}; "
        f"ONNX validation accuracy {onnx_accuracy:.3f})."
    )


def main() -> None:
    parser = argparse.ArgumentParser(description="Train and export the offline insect classifier.")
    parser.add_argument("--download", action="store_true", help="Download CC0/CC BY iNaturalist photos first.")
    parser.add_argument(
        "--download-new-classes-only",
        action="store_true",
        help="When downloading, skip classes that already have local images.",
    )
    parser.add_argument("--epochs", type=int, default=8)
    parser.add_argument("--output-dir", type=Path, default=OUTPUT_ROOT)
    arguments = parser.parse_args()
    if arguments.epochs < 1:
        parser.error("--epochs must be at least 1")
    if arguments.download_new_classes_only and not arguments.download:
        parser.error("--download-new-classes-only requires --download")
    if arguments.download:
        download_open_images(arguments.download_new_classes_only)
    train(arguments.epochs, arguments.output_dir)


if __name__ == "__main__":
    main()
