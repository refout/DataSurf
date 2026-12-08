"""定位 DataGrip 数据源对话框的 IntelliJ UI Form 与图标资源。

IntelliJ 的 UI 表单以 .form (XML) 打包在 jar 内，可据此还原控件结构、标签文本与网格行。
只读，不落盘。
"""
import os
import zipfile

ROOT = r"C:\Users\xizxi\AppData\Local\Programs\DataGrip"
NEEDLES = ("datasource", "dsconfig", "dbconfig", "connectionconfig")

hits = []
for dirpath, _d, files in os.walk(ROOT):
    for fn in files:
        if not fn.endswith(".jar"):
            continue
        try:
            zf = zipfile.ZipFile(os.path.join(dirpath, fn))
        except Exception:
            continue
        for entry in zf.namelist():
            low = entry.lower()
            if not low.endswith(".form"):
                continue
            if any(n in low for n in NEEDLES):
                hits.append((fn, entry))
        for entry in zf.namelist():
            low = entry.lower()
            if low.endswith((".svg", ".png")) and "datasource" in low:
                hits.append((fn, "ICON " + entry))

for fn, entry in hits[:80]:
    print(f"{fn} :: {entry}")
print("total", len(hits))
