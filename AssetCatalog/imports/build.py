"""Rebuild the offline import history. Python 3.9+, standard library only."""
from datetime import date
from html import escape
import json
from pathlib import Path
import re

ROOT = Path(__file__).resolve().parent


def render_batch(file):
    batch = json.loads(file.read_text(encoding="utf-8-sig"))
    day = date.fromisoformat(file.parent.name[:10])
    if not re.fullmatch(r"[0-9]{4}-[0-9]{2}-[0-9]{2}-[a-z0-9-]+", file.parent.name):
        raise ValueError(file)
    cards = []
    seen = set()
    for item in batch["items"]:
        path = item["prefab"]
        stem = Path(path).stem
        if not path.startswith("Assets/") or not path.endswith(".prefab") or stem in seen:
            raise ValueError(path)
        seen.add(stem)
        views = []
        for suffix, label in (("angled", "Зблизька"), ("top", "Згори")):
            image = file.parent / f"{stem}-{suffix}.png"
            if not image.is_file():
                raise FileNotFoundError(image)
            url = escape(image.relative_to(ROOT).as_posix())
            views.append(f'<a href="{url}" title="{label}"><img loading="lazy" alt="{escape(stem)} · {label}" src="{url}"></a>')
        fields = [("Архів", item["source"]), ("Габарити X × Y × Z", item["size"]),
                  ("Трикутники до → після", f'{item["before"]} → {item["after"]}'),
                  ("Матеріали", item["materials"]), ("Текстура", item["texture"]),
                  ("Колайдери", item["colliders"]), ("Примітка", item.get("note"))]
        details = "".join(f"<dt>{key}</dt><dd>{escape(str(value))}</dd>" for key, value in fields if value is not None)
        cards.append(f"""<article id="{file.parent.name}-{escape(stem)}">
<div class="views">{''.join(views)}</div><div class="body">
<small>{escape(item['action'])}</small><h3>{escape(stem)}</h3>
<code>{escape(path)}</code>
<details><summary>Джерело й параметри</summary><dl>{details}</dl></details></div></article>""")
    if not cards:
        raise ValueError(f"Empty batch: {file}")
    return f"""<section id="{file.parent.name}">
<header><time datetime="{day}">{day:%d.%m.%Y}</time><h2>{escape(batch['title'])}</h2>
<span>Об’єктів у партії · {len(cards)}</span></header>
<p>{escape(batch['notes'])}</p><div class="grid">{''.join(cards)}</div></section>"""


def main():
    batches = sorted(ROOT.glob("*/batch.json"), reverse=True)
    if not batches:
        raise ValueError("No batches found")
    body = "\n".join(map(render_batch, batches))
    template = (ROOT / "template.html").read_text(encoding="utf-8-sig")
    output = template.replace("<!-- batches -->", body)
    (ROOT / "index.html").write_bytes(output.encode("utf-8"))


if __name__ == "__main__":
    main()
