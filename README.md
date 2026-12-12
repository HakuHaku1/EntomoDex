# GagambaDex

GagambaDex is an offline-first insect field guide and photo-identification app. It lets users browse a species catalog, scan an insect from a camera or gallery image, and keep a local collection of sightings.

> Developed for our **Intermediate Mobile Programming** course by **Mikaela Paula R. Orillosa**, **Luis Fernando A. Nival**, and **Hakuryu A. Kato**.

## Technologies and languages

- **C#** — application logic, services, view models, and Android/iOS/Windows platform code.
- **XAML** — .NET MAUI screens, layouts, shared styles, and colors.
- **Python** — model-training and species-data tooling under `tools/`; this is not required to run the mobile app.
- **JSON** — packaged species catalog, collection exports, and model-training metadata.
- **XML** — Android manifest/resources and .NET project configuration.

## App framework and backend

- **.NET MAUI 10** — cross-platform mobile UI framework; the project targets Android, iOS, Mac Catalyst, and Windows where supported by the build environment.
- **SQLite** (`sqlite-net-pcl`) — local on-device database for species and saved sightings. There is no remote API or cloud database backend; the app's data and scanner are designed to work offline.
- **ONNX Runtime** — runs the packaged ResNet-18 insect classifier on-device. The current model recognizes 18 species; the field-guide catalog may include species not yet supported by the model.
- **SkiaSharp** — decodes and prepares images for classification.
- **CommunityToolkit.Mvvm** — MVVM view-model and command helpers.

## Main features

- Browse and search the insect field guide, with order filters.
- Identify an insect using a camera photo or a selected gallery image.
- Save a predicted species or record an unknown sighting.
- Review and export the local sighting collection.
- Adjust trainer, display, sorting, and scanner-confidence settings.

## Build

Open `GagambaDex/GagambaDex.csproj` in Visual Studio with the .NET MAUI workload installed, select an available target, and build or run the app. To build Android from the repository root:

group by 
hakuryu kato
mikaela orillosa
luis fernando nival

```powershell
dotnet build GagambaDex\GagambaDex.csproj -f net10.0-android
```

The scanner training workflow and photo-data instructions are documented in [`tools/README.md`](tools/README.md).
