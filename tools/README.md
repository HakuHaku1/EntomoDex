# Offline insect classifier training

The scanner uses a ResNet-18 image classifier exported to ONNX. The training script can download research-grade iNaturalist observations with CC0 or CC BY photos, retains photo attribution in `training-data/inat-attribution.csv`, fine-tunes and exports the model, then runs the validation set through ONNX Runtime. It writes the ONNX model and ordered labels to `GagambaDex/Resources/Raw`; validation metrics are saved under `training-data`.

## Train with open data

From the repository root, add 100 frequently observed Philippine insect species plus 12 globally high-coverage species to the catalog, install the training dependencies, and train the scanner:

```powershell
python tools\add_philippine_insect_species.py
python tools\add_open_license_insect_species.py
python -m pip install -r tools\requirements-training.txt
python tools\train_classifier.py --download
```

The Philippine species are selected from iNaturalist Philippine observations; the supplemental species are selected from globally available insect observations with open licenses. The trainer searches globally for research-grade images with CC0 or CC BY licenses to improve class coverage. It still requires at least 24 training and 6 validation photos per species, so some catalog species may not qualify as scanner labels. The script uses the existing `training-data/train` and `training-data/validation` folders. iNaturalist photos are split deterministically between those folders. You can also add your own correctly labeled photos there, using the `label` values in `GagambaDex/Resources/Raw/species.json` as the class folder names. Photos must not be copied between train and validation.

Classes with fewer than 24 training or 6 validation photos are omitted from the exported model. Non-insect entries such as the Chinese mitten crab are not downloaded for this insect classifier. Add more suitably licensed or personally owned photos to support omitted species. Review the class list and validation accuracy in `training-data/classifier_training_metrics.json` before relying on predictions; this initial model is not a substitute for expert identification.

The iNaturalist image files and attribution CSV remain in `training-data` and are not packaged into the app. The ONNX model and label list are packaged automatically as raw app assets. Keep the attribution CSV with any redistribution of the training image collection and comply with each photo's license.
