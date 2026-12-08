"""导出 DataGrip 网格列头动作的权威键表（中文语言包）。

输出 action.Console.TableResult.* / group.* 的完整 key=value，按 key 排序。
不依赖截图，直接来自官方语言包资源。
"""
import os
import zipfile

ROOT = r"C:\Users\xizxi\AppData\Local\Programs\DataGrip"
TARGETS = ("localization-zh.jar", "intellij.grid.core.impl.jar")
PREFIX_OK = ("action.Console.TableResult.", "group.Console.TableResult.")
EXTRA = ("sort", "column", "pin", "hide", "filter")

rows = {}
for dirpath, _d, files in os.walk(ROOT):
    for fn in files:
        if fn not in TARGETS:
            continue
        zf = zipfile.ZipFile(os.path.join(dirpath, fn))
        for entry in zf.namelist():
            if not entry.endswith("DataGridBundle.properties"):
                continue
            txt = zf.read(entry).decode("utf-8", "ignore")
            for line in txt.splitlines():
                if "=" not in line or line.lstrip().startswith("#"):
                    continue
                k, _, v = line.partition("=")
                k = k.strip()
                if not (k.startswith(PREFIX_OK) or (k.startswith("action.") and any(s in k.lower() for s in EXTRA))):
                    continue
                if not k.endswith(".text"):
                    continue
                rows.setdefault(k, {})[fn] = v.strip()

for k in sorted(rows):
    zh = rows[k].get("localization-zh.jar", "")
    en = rows[k].get("intellij.grid.core.impl.jar", "")
    print(f"{k}\n    zh: {zh}\n    en: {en}")
print(f"\n共 {len(rows)} 条")
