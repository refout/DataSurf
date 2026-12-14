"""Rebuild the 5000-table SQLite schema-tree probe database.

Used by the DS_UI_PERF / DS_UI_PERF_TREE_ONLY=1 schema-tree probe. The DB is
gitignored (*.sqlite) and is not a committed artifact; recreate it before each
tree-perf round:

    python tools/seed-schema-perf-db.py

Optional switches:
    --tables N     number of tables to create (default 5000)
    --out PATH     output file (default artifacts/schema-perf-20261214/ds-schema-5000.db)

Each table has one column ``c1 integer``; row counts do not affect the Desktop
tree-assembly measurement, so tables are kept empty on purpose.
"""

import argparse
import os
import sqlite3


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--tables", type=int, default=5000)
    parser.add_argument(
        "--out",
        default=os.path.join("artifacts", "schema-perf-20261214", "ds-schema-5000.db"),
    )
    args = parser.parse_args()

    out_dir = os.path.dirname(os.path.abspath(args.out))
    os.makedirs(out_dir, exist_ok=True)
    if os.path.exists(args.out):
        os.remove(args.out)

    conn = sqlite3.connect(args.out)
    try:
        for i in range(args.tables):
            name = "ds_t_{:04d}".format(i)
            conn.execute("create table {} (c1 integer)".format(name))
        conn.commit()
    finally:
        conn.close()

    size_mb = os.path.getsize(args.out) / (1024.0 * 1024.0)
    print("seeded tables={} file={} size_mb={:.1f}".format(args.tables, args.out, size_mb))


if __name__ == "__main__":
    main()
