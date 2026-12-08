"""在整个 DataGrip 安装目录的 jar 内按字面量检索网格动作的实现键。

用于核实我们的列头菜单动作是否真实存在（不是靠文档猜），并拿到其资源键。
"""
import os
import zipfile

ROOT = r"C:\Users\xizxi\AppData\Local\Programs\DataGrip"
NEEDLES = ("ResetColumnWidth", "ClearSort", "FitColumnWidth", "AddToSort", "LocalFilter", "HighlightLanguage")
found = {n: [] for n in NEEDLES}
n_props = 0

for dirpath, _d, files in os.walk(ROOT):
    for fn in files:
        if not fn.endswith(".jar"):
            continue
        path = os.path.join(dirpath, fn)
        try:
            zf = zipfile.ZipFile(path)
        except Exception:
            continue
        for entry in zf.namelist():
            if not entry.endswith(".properties"):
                continue
            try:
                txt = zf.read(entry).decode("utf-8", "ignore")
            except Exception:
                continue
            n_props += 1
            for n in NEEDLES:
                if n.lower() in txt.lower():
                    for line in txt.splitlines():
                        if n.lower() in line.lower():
                            found[n].append((fn, entry, line.strip()[:120]))

for n in NEEDLES:
    print(f"--- {n}: {len(found[n])} 条 ---")
    for fn, entry, line in found[n][:8]:
        print(f"  [{fn}] {entry} :: {line}")
print("scanned_properties=", n_props)
