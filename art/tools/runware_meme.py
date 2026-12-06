"""Asks GPT Image on Runware for the mod's joke poster: the Axebot crowned in the middle of an absurdly
overdone award advertisement that shouts "이건 제대로 된 암컷이다..!" (this is a proper female) about what is
plainly a rusty robot, with nonsense about the Spire on every badge.

    python art/tools/runware_meme.py --dry-run          # print the request, send nothing
    python art/tools/runware_meme.py                    # one poster, medium quality (about $0.08)
    python art/tools/runware_meme.py --quality high     # sharper small lettering, several times the price

The look is that of a meme picture the user showed (2026-12-06): it is only described in words here; that
picture is not sent to the model, and nobody in it is drawn. The model is shown the mod's own robot
(art/gen/cards/robot.png, see runware_cards.py). Posters land in art/gen/meme/ with the request and its cost.
"""

import argparse
import base64
import json
import sys
import time
import urllib.request
import uuid

from runware_cards import DESIGN, ROBOT
from runware_heads import REPO, api_key, call

OUT = REPO / "art" / "gen" / "meme"
SIZE = (2048, 1536)
MODEL = "openai:gpt-image@2.6-sunburst"

# Every piece of writing on the poster: (where and on what, the Korean, the small English under it or "").
WORDS = [
    ("the HEADLINE, enormous, across the lower middle, in fat 3D gold chrome letters with a jewelled rim and sparkles", "이건 제대로 된 암컷이다..!", ""),
    ("a red ribbon banner right under the headline, gold letters, a star at each end", "", "THIS IS A PROPER FEMALE!!"),
    ("a thin line under the ribbon", "첨탑이 인정한 단 하나의 진실! 이건 제대로 된 암컷이다..!", "THE ONE AND ONLY TRUTH RECOGNIZED BY THE SPIRE!"),
    ("a red ribbon banner with golden wings across the top middle", "첨탑의 진리! 고대인도 인정한 최고의 발견!", "THE TRUTH OF THE SPIRE!"),
    ("a big round badge in a golden laurel wreath, top left", "전 첨탑 암컷 1위!", "SPIRE-WIDE FEMALE RANKING No.1"),
    ("a slanted red rubber stamp near that badge", "공식 인증!", "OFFICIALLY CERTIFIED"),
    ("a dark panel of five gold-framed lines, each with a tick, upper left", "녹슨 완성도! / 차원이 다른 쇳덩이! / 첨탑 역사상 최고! / 전설의 도끼날! / 그냥... 암컷 그 자체!", ""),
    ("a dark panel of four lines with ticks, upper right", "전 첨탑 시청률 99.9999%! / 1막 화제성 1위! / 고대인도 인정! / 암컷 만족도 1000%!", ""),
    ("a glowing purple disc with a big infinity sign, top right corner", "무한 암컷!", "INFINITE FEMALE!"),
    ("a parchment certificate with a gold frame and a wax seal, right of the robot", "네오우 공인 인증서 / 이건 제대로 된 암컷이다..!", "(This is a proper female!)"),
    ("a magenta badge with gold trim, left side", "역사에 길이 남을 레전드 암컷!", "A LEGENDARY FEMALE"),
    ("a stack of four gold-edged book spines, left side", "암컷 개론 / 현대 암컷론 / 잘라봇 암컷학 / 암컷의 모든 것", ""),
    ("a round laurel seal under a tiny graduation cap, left of the robot", "암컷학 명예박사", ""),
    ("a round gold medal hanging on the robot's belly", "암컷 No.1", ""),
    ("the plaque of a big golden trophy, right side", "전 첨탑 암컷 대상", "SPIRE FEMALE GRAND PRIZE!"),
    ("a small tilted sticker on the robot's shoulder socket", "철분 100%", ""),
    ("a small tilted sticker near the robot's axe", "성별: 도끼", ""),
    ("a small star-shaped sticker", "로봇 아님 (진짜임)", ""),
    ("a small gold coin-shaped badge", "상인도 인정!", ""),
    ("a small purple badge", "승천 20급 암컷", ""),
    ("a small speech bubble from the robot", "삐빅.", ""),
    ("ONE small plain cardboard sign held up by one worried little figure deep in the cheering crowd, the only dull thing in the picture", "저거 로봇인데요", ""),
    ("a big round badge in a golden laurel wreath, bottom left", "암컷 종합지수 10,000,000%", "(FEMALE TOTAL INDEX)"),
    ("a row of six small round blue-and-gold badges along the bottom", "녹슨 미모 / 초월적 쇳내 / 1막급 존재감 / 보스급 완성도 / 유물급 가치 / 영원한 전설", ""),
    ("a jagged red-and-gold shout burst, bottom right, with a megaphone", "지금, 전 첨탑이 외친다! 이건 제대로 된 암컷이다..!", "THE WHOLE SPIRE IS SHOUTING NOW!!"),
    ("a news ticker bar along the very bottom edge, with a red label at its left end reading 실시간 속보", "속보! 전 첨탑이 방금 인정! \"이건 제대로 된 암컷이다..!\" / 1막 전역에서 축제 개최! / 상인, 기념 세일 0% 할인! / \"저거 로봇인데요\" 발언자 실종", ""),
]

PROMPT = (
    "Draw one absurdly over-the-top, maximalist joke poster in the style of a gaudy Korean internet meme "
    "that parodies a bombastic award advertisement: every centimetre is crammed, nothing is calm, nothing is "
    "empty. Glossy digital illustration with airbrushed shine, 3D gold chrome lettering, jewels, lens flares "
    "and sparkles everywhere; the colours are royal purple, gold, crimson and electric blue. It must look "
    "ridiculous on purpose: far too many badges, ribbons, laurel wreaths, seals, certificates, trophies, "
    "fireworks and confetti, all shouting the same thing.\n"
    "THE JOKE: the poster solemnly declares that its hero is \"a proper female\", and the hero is very "
    "obviously a rusty iron robot. Nothing about the robot is feminine or human: no eyelashes, no lips, no "
    "hair, no dress, no human face. It is exactly the robot of the reference picture, treated as a queen.\n"
    "The reference picture shows that robot three times (standing, with its arms spread, and its head "
    "alone); it is there for what the robot looks like, not for how to draw the poster. The robot:\n" + DESIGN + "\n"
    "THE HERO, in the middle, from the knees up, a third of the picture's width: the robot facing the viewer, "
    "proud, its hammer arm raised like a clenched fist, its axe arm at its side. On its anvil head sits a "
    "huge jewelled golden crown with a red velvet cap; over its ball body hangs a crimson royal cloak with a "
    "white ermine collar and gold chains; a tiny clip-on microphone is pinned to its belly grate; behind it a "
    "blazing golden sunburst halo with spread golden wings.\n"
    "AROUND IT, packed tight: a dazzling fantasy palace of gold-and-purple spires under a cosmic sky with "
    "planets, a galaxy and fireworks; golden statues of the same robot on pillars; a pair of golden winged "
    "anvils; a roaring golden lion's head; a rocket shaped like a stone hammer taking off; a cat in an "
    "astronaut suit and sunglasses giving a thumbs up; a giant golden trophy; little inset screens that show "
    "the robot's head again; and along the bottom a huge cheering crowd of tiny identical robots of the same "
    "model waving glow sticks and hearts.\n"
    "THE WRITING. The poster is covered in Korean writing. Write every Korean text below EXACTLY, letter for "
    "letter, with correct Hangul, in bold clean Korean display type that can be read; the small English "
    "lines sit under their Korean in small capitals. Do not invent other Korean sentences: where more "
    "writing is wanted, repeat these.\n"
    + "\n".join(
        f"{number}. On {where}: " + (f"\"{korean}\"" if korean else "") + (" with, small, " if korean and english else "")
        + (f"\"{english}\"" if english else "")
        for number, (where, korean, english) in enumerate(WORDS, 1))
)


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--quality", choices=["medium", "high"], default="medium")
    parser.add_argument("--dry-run", action="store_true", help="print the request, send nothing")
    arguments = parser.parse_args()

    task = {
        "taskType": "imageInference",
        "taskUUID": str(uuid.uuid4()),
        "model": MODEL,
        "positivePrompt": PROMPT,
        "width": SIZE[0],
        "height": SIZE[1],
        "outputFormat": "PNG",
        "outputType": "URL",
        "includeCost": True,
        "deliveryMethod": "async",
        "settings": {"quality": arguments.quality, "thinkingLevel": "high"},
    }
    print(f"[meme] {MODEL}, {SIZE[0]}x{SIZE[1]}, {arguments.quality}, {len(PROMPT)} letters of request", flush=True)
    if arguments.dry_run:
        print(PROMPT)
        print("(dry run: nothing sent)")
        return
    if not ROBOT.exists():
        sys.exit(f"{ROBOT} is not there yet: build it first (runware_cards.py robot).")

    OUT.mkdir(parents=True, exist_ok=True)
    stem = OUT / f"proper_female_{arguments.quality}_{time.strftime('%Y%m%d_%H%M%S')}"
    record = dict(task)
    key = api_key()
    task["inputs"] = {"referenceImages": ["data:image/png;base64," + base64.b64encode(ROBOT.read_bytes()).decode("ascii")]}
    row = call(key, task)
    wait = 4.0
    while row.get("status", "processing") == "processing" and not row.get("imageURL"):
        time.sleep(wait)
        wait = min(wait * 1.3, 15.0)
        row = call(key, {"taskType": "getResponse", "taskUUID": task["taskUUID"]})
    record["answer"] = {name: value for name, value in row.items() if name != "imageBase64Data"}
    stem.with_suffix(".json").write_text(json.dumps(record, ensure_ascii=False, indent=2), encoding="utf-8")
    if not row.get("imageURL"):
        sys.exit(f"[meme] no picture came back: {json.dumps(row, ensure_ascii=False)[:800]}")
    with urllib.request.urlopen(row["imageURL"], timeout=300) as response:
        stem.with_suffix(".png").write_bytes(response.read())
    print(f"[meme] saved {stem.with_suffix('.png')} cost ${row.get('cost')}", flush=True)


if __name__ == "__main__":
    main()
