"""Shared by audio curation tools, with no Blender or imaging dependency."""

import json


def preview_fields(folder):
    """Keep the current illustration and its palette when replacing audio metadata."""
    manifest = folder / "pack.json"
    previous = json.loads(manifest.read_text(encoding="utf-8-sig")) if manifest.is_file() else {}
    fields = {"previewImage": previous.get("previewImage", "preview.png")}
    for key in ("previewBackground", "previewAccent"):
        if key in previous:
            fields[key] = previous[key]
    return fields
