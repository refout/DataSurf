"""在 DataGrip 安装目录的 jar 内检索分页控件相关文案键。

只读，不解压到磁盘；输出命中的 jar / 文件 / 行。
"""
import io
import os
import zipfile

ROOT = r"C:\Users\xizxi\AppData\Local\Programs\DataGrip\lib"
KEYS = ("pager", "Page size", "page-size", "pageSize", "of {0}", "Page ")

hits = 0
scanned = 0
for dirpath, _dirs, files in os.walk(ROOT):
    for fn in files:
        if not fn.lower().endswith(".jar"):
            continue
        path = os.path.join(dirpath, fn)
        try:
            zf = zipfile.ZipFile(path)
        except Exception:
            continue
        scanned += 1
        for entry in zf.namelist():
            if not entry.endswith((".properties", ".xml")):
                continue
            low = entry.lower()
            if "bundle" not in low and "messages" not in low and not low.endswith(".xml"):
                continue
            try:
                data = zf.read(entry)
            except Exception:
                continue
            text = data.decode("utf-8", "ignore")
            for line in text.splitlines():
                if any(k.lower() in line.lower() for k in ("pager", "pagesize", "page size")):
                    print(f"{fn} :: {entry} :: {line.strip()[:160]}")
                    hits += 1
                    if hits > 60:
                        print("... truncated")
                        raise SystemExit
print(f"scanned_jars={scanned} hits={hits}")
