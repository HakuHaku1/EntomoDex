from __future__ import annotations

import json
import time
from pathlib import Path

from add_philippine_insect_species import (
    INSECTA_TAXON_ID,
    SPECIES_FILE,
    get_taxonomy,
    make_species_record,
    request_json,
)

ADDITIONAL_SPECIES = 12
MIN_OPEN_OBSERVATIONS = 36


def main() -> None:
    with SPECIES_FILE.open(encoding="utf-8") as source:
        species = json.load(source)

    existing_names = {
        item.get("scientificName", "").casefold()
        for item in species
        if item.get("scientificName")
    }
    existing_ids = {
        item["iNaturalistTaxonId"]
        for item in species
        if isinstance(item.get("iNaturalistTaxonId"), int)
    }
    if sum("iNaturalistTaxonId" in item for item in species) >= 100 + ADDITIONAL_SPECIES:
        print("The catalog already contains the high-coverage insect additions.")
        return

    response = request_json("observations/species_counts", {
        "taxon_id": str(INSECTA_TAXON_ID),
        "photo_license": "cc0,cc-by",
        "per_page": "500",
        "page": "1",
    })
    candidates = []
    for result in response.get("results", []):
        taxon = result.get("taxon", {})
        if (taxon.get("rank") == "species"
                and result.get("count", 0) >= MIN_OPEN_OBSERVATIONS
                and taxon.get("id") not in existing_ids
                and taxon.get("name", "").casefold() not in existing_names):
            candidates.append(taxon)
            existing_ids.add(taxon["id"])
            existing_names.add(taxon["name"].casefold())
            if len(candidates) == ADDITIONAL_SPECIES:
                break

    if len(candidates) < ADDITIONAL_SPECIES:
        raise RuntimeError(
            f"Found only {len(candidates)} insect species with at least "
            f"{MIN_OPEN_OBSERVATIONS} CC0/CC BY observations; "
            f"{ADDITIONAL_SPECIES} are required."
        )

    time.sleep(1.1)
    taxonomy = get_taxonomy(candidates)
    used_labels = {item["label"] for item in species}
    additions = [make_species_record(taxon, taxonomy, used_labels) for taxon in candidates]
    species.extend(additions)

    temporary_file = SPECIES_FILE.with_suffix(".json.tmp")
    temporary_file.write_text(json.dumps(species, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    temporary_file.replace(SPECIES_FILE)
    print(f"Added {len(additions)} globally high-coverage insect species.")


if __name__ == "__main__":
    main()
