"""从 DataGrip 数据库相关 jar 中提取两类权威信息（只读）。

1) 分页控件文案：messages bundle 中 key 或 value 含 page 的条目
2) 网格动作 ID：plugin.xml 中 id 含 sort / column / filter 的 action，含默认键位
"""
import os
import re
import zipfile

LIB = r"C:\Users\xizxi\AppData\Local\Programs\DataGrip\lib"
DB_JAR_HINTS = ("intellij.database", "intellij.datagrip")

page_re = re.compile(r"(?i)(^|[.\-])page([.\-]|$)")
action_re = re.compile(r'<action\s+id="([^"]*(?:sort|column|filter|page)[^"]*)"([^>]*)>', re.I)
kb_re = re.compile(r'<keyboard-shortcut[^>]*keymap="([^"]*)"[^>]*>(.*?)</keyboard-shortcut>', re.S)


def iter_jars():
    for dirpath, _d, files in os.walk(LIB):
        for fn in files:
            if fn.endswith(".jar") and any(h in fn for h in DB_JAR_HINTS):
                yield os.path.join(dirpath, fn), fn


page_lines = []
actions = {}
for path, fn in iter_jars():
    try:
        zf = zipfile.ZipFile(path)
    except Exception:
        continue
    for entry in zf.namelist():
        if entry.endswith(".properties") and "messages" in entry.lower():
            txt = zf.read(entry).decode("utf-8", "ignore")
            for line in txt.splitlines():
                if "=" not in line or line.lstrip().startswith("#"):
                    continue
                k, _, v = line.partition("=")
                if page_re.search(k) or re.search(r"(?i)page ?size|page \d|\bof\b.*page", v):
                    page_lines.append((fn, entry, k.strip(), v.strip()[:120]))
        elif entry.endswith(".xml") and entry.count("/") <= 1:
            txt = zf.read(entry).decode("utf-8", "ignore")
            for m in action_re.finditer(txt):
                actions.setdefault(m.group(1), set()).add(fn)

print("=== 分页相关文案 ===")
seen = set()
for fn, entry, k, v in page_lines:
    sig = (k, v)
    if sig in seen:
        continue
    seen.add(sig)
    print(f"{k} = {v}    [{entry}]")

print("\n=== 含 sort/column/filter/page 的动作 ID ===")
for aid in sorted(actions):
    print(aid, "  <-", ",".join(sorted(actions[aid])[:2]))

print(f"\npage_entries={len(seen)} actions={len(actions)}")
