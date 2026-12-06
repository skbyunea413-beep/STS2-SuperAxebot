"""Enlarges a picture with one of Runware's upscalers, keeping what is drawn as it is.

    python art/tools/runware_upscale.py art/gen/heads/some_sheet.png --model esrgan
    python art/tools/runware_upscale.py art/gen/heads/some_sheet.png --model pimage --factor 2

The result lands beside the picture as <name>_up_<model>.png, with the request and its cost in a .json.
The key is found the same way as in runware_heads.py.
"""

import argparse
import base64
import json
import time
import urllib.request
import uuid
from pathlib import Path

from runware_heads import api_key, call

# Prices from https://runware.ai/docs/models/<id>/schema.json on 2026-12-04, for a picture about 1024 across.
MODELS = {
    # $0.0006 at 2x, $0.0013 at 4x. Sharpens edges, flattens fine grain.
    "esrgan": {"air": "runware:504@1", "factors": (2, 4)},
    # $0.003 at 2x.
    "swinir": {"air": "runware:503@1", "factors": (2, 4)},
    # $0.005 up to 4 megapixels out, $0.01 up to 8. Made for generated pictures; its two "enhance" switches
    # are left off because they redraw things.
    "pimage": {"air": "prunaai:p-image@upscale", "factors": tuple(range(2, 17))},
}


def upscale(picture: Path, model: str, factor: int) -> Path:
    settings = MODELS[model]
    if factor not in settings["factors"]:
        raise SystemExit(f"{model} cannot enlarge {factor} times: {settings['factors']}")
    task = {
        "taskType": "upscale",
        "taskUUID": str(uuid.uuid4()),
        "model": settings["air"],
        "upscaleFactor": factor,
        "outputFormat": "PNG",
        "outputType": "URL",
        "includeCost": True,
        "deliveryMethod": "async",
    }
    record = dict(task)
    kind = "png" if picture.suffix.lower() == ".png" else "jpeg"
    encoded = base64.b64encode(picture.read_bytes()).decode("ascii")
    task["inputs"] = {"image": f"data:image/{kind};base64,{encoded}"}
    key = api_key()
    row = call(key, task)
    wait = 3.0
    while row.get("status", "processing") == "processing" and not row.get("imageURL"):
        time.sleep(wait)
        wait = min(wait * 1.3, 12.0)
        row = call(key, {"taskType": "getResponse", "taskUUID": task["taskUUID"]})
    target = picture.with_name(f"{picture.stem}_up_{model}.png")
    record["answer"] = row
    target.with_suffix(".json").write_text(json.dumps(record, ensure_ascii=False, indent=2), encoding="utf-8")
    if not row.get("imageURL"):
        raise SystemExit(f"[{model}] no picture came back: {json.dumps(row, ensure_ascii=False)[:800]}")
    with urllib.request.urlopen(row["imageURL"], timeout=300) as response:
        target.write_bytes(response.read())
    print(f"[{model}] saved {target} cost ${row.get('cost')}", flush=True)
    return target


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("picture", type=Path)
    parser.add_argument("--model", choices=sorted(MODELS), default="esrgan")
    parser.add_argument("--factor", type=int, default=2)
    arguments = parser.parse_args()
    upscale(arguments.picture, arguments.model, arguments.factor)


if __name__ == "__main__":
    main()
