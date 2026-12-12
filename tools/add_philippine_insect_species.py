from __future__ import annotations

import json
import re
import time
import urllib.parse
import urllib.request
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SPECIES_FILE = ROOT / "GagambaDex" / "Resources" / "Raw" / "species.json"
API_ROOT = "https://api.inaturalist.org/v1"
INSECTA_TAXON_ID = 47158
PHILIPPINES_PLACE_ID = 6873
ADDITIONAL_SPECIES = 100
PAGE_SIZE = 500


def request_json(path: str, parameters: dict[str, str]) -> dict:
    url = f"{API_ROOT}/{path}?{urllib.parse.urlencode(parameters)}"
    request = urllib.request.Request(
        url,
        headers={"User-Agent": "GagambaDex-Philippine-Insect-Classifier/1.0"},
    )
    with urllib.request.urlopen(request, timeout=30) as response:
        return json.load(response)


def slugify(scientific_name: str, taxon_id: int) -> str:
    slug = re.sub(r"[^a-z0-9]+", "-", scientific_name.casefold()).strip("-")
    return f"{slug}-{taxon_id}" if not slug else slug


def get_candidates(existing_names: set[str]) -> list[dict]:
    candidates: list[dict] = []
    page = 1
    while len(candidates) < ADDITIONAL_SPECIES:
        response = request_json("observations/species_counts", {
            "place_id": str(PHILIPPINES_PLACE_ID),
            "taxon_id": str(INSECTA_TAXON_ID),
            "per_page": str(PAGE_SIZE),
            "page": str(page),
        })
        results = response.get("results", [])
        if not results:
            break
        for result in results:
            taxon = result.get("taxon", {})
            name = taxon.get("name", "")
            taxon_id = taxon.get("id")
            if (taxon.get("rank") == "species" and isinstance(taxon_id, int)
                    and name and name.casefold() not in existing_names):
                candidates.append(taxon)
                existing_names.add(name.casefold())
                if len(candidates) == ADDITIONAL_SPECIES:
                    break
        page += 1
        time.sleep(1.1)
    if len(candidates) < ADDITIONAL_SPECIES:
        raise RuntimeError(
            f"Found only {len(candidates)} new Philippine insect species; "
            f"{ADDITIONAL_SPECIES} are required."
        )
    return candidates


def get_taxonomy(candidates: list[dict]) -> dict[int, dict]:
    taxon_ids = {taxon["id"] for taxon in candidates}
    for taxon in candidates:
        taxon_ids.update(taxon.get("ancestor_ids", []))

    taxonomy: dict[int, dict] = {}
    ids = sorted(taxon_ids)
    for offset in range(0, len(ids), 150):
        chunk = ids[offset:offset + 150]
        response = request_json("taxa", {
            "id": ",".join(map(str, chunk)),
            "per_page": str(len(chunk)),
        })
        for taxon in response.get("results", []):
            taxonomy[taxon["id"]] = taxon
        time.sleep(1.1)
    return taxonomy


def make_species_record(taxon: dict, taxonomy: dict[int, dict], used_labels: set[str]) -> dict:
    ancestor_ids = taxon.get("ancestor_ids", [])
    ancestors = [taxonomy[taxon_id] for taxon_id in ancestor_ids if taxon_id in taxonomy]
    order = next((item["name"] for item in reversed(ancestors) if item.get("rank") == "order"), None)
    family = next((item["name"] for item in reversed(ancestors) if item.get("rank") == "family"), None)
    if not order or not family:
        raise RuntimeError(f"Taxonomy hierarchy is incomplete for {taxon['name']}.")

    label = slugify(taxon["name"], taxon["id"])
    if label in used_labels:
        label = f"{label}-{taxon['id']}"
    used_labels.add(label)
    return {
        "label": label,
        "scientificName": taxon["name"],
        "commonName": taxon.get("preferred_common_name"),
        "localName": None,
        "order": order,
        "family": family,
        "habitat": "Recorded in the Philippines.",
        "description": "A Philippine iNaturalist species record. Confirm image-based suggestions with a local field guide or expert.",
        "dangerLevel": "Unknown",
        "isDiscovered": False,
        "iNaturalistTaxonId": taxon["id"],
    }


def main() -> None:
    with SPECIES_FILE.open(encoding="utf-8") as source:
        species = json.load(source)
    generated_count = sum("iNaturalistTaxonId" in item for item in species)
    if generated_count >= ADDITIONAL_SPECIES:
        print(f"The catalog already contains {generated_count} iNaturalist insect additions.")
        return
    if generated_count:
        raise RuntimeError(
            f"The catalog already contains {generated_count} generated entries; "
            "review the catalog before adding another batch."
        )

    existing_names = {
        item.get("scientificName", "").casefold()
        for item in species
        if item.get("order", "").casefold() != "decapoda"
    }
    existing_names.discard("")
    candidates = get_candidates(existing_names)
    taxonomy = get_taxonomy(candidates)
    used_labels = {item["label"] for item in species}
    added = [make_species_record(taxon, taxonomy, used_labels) for taxon in candidates]
    species.extend(added)

    temporary_file = SPECIES_FILE.with_suffix(".json.tmp")
    temporary_file.write_text(json.dumps(species, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    temporary_file.replace(SPECIES_FILE)
    print(f"Added {len(added)} Philippine insect species; catalog now contains {len(species)} records.")


if __name__ == "__main__":
    main()
