# CORE-EDGE 控制台探针汇总

总计格数：115
- LIMIT: 11
- PASS: 92
- SKIP: 12

| Provider | Category | Case | Expected | Actual | CLR | Conclusion |
| --- | --- | --- | --- | --- | --- | --- |
| postgres | lob | text-small | unicode text byte-identical | string[75] emoji=👨‍💻 🌍 CJK=中文测试 RTL=שלום עולם sp… | System.String | PASS |
| postgres | lob | blob-8mb | byte[8000000] sha256 match | byte[8000000] sha256=35ED18BEE3FB05D317C18F556F90CEFFB9B0A4605FA8912D63D80540A7654C48 | System.Byte[] | PASS |
| postgres | lob | text-1mb | string[1000000] sha256 match | string[1000000] prefix-中文-klmnopqrstuvwxyzabcdefghijklmn… | System.String | PASS |
| postgres | lob | grid-truncate-view | 网格截断后可查看全文/导出完整（UI） | 待桌面空闲补测 |  | SKIP |
| postgres | binary | control-bytes | byte[12] 00 0A EF BB BF 41 00 42 C4 E3 BA C3 | 00 0A EF BB BF 41 00 42 C4 E3 BA C3 | System.Byte[] | PASS |
| postgres | binary | grid-no-crash | 网格不崩、不静默显空白（UI） | 待桌面空闲补测 |  | SKIP |
| postgres | numeric | high-precision | 高精度数字往返不丢位 | 12345678901234567.1234567890 | System.Decimal | PASS |
| postgres | numeric | double-0.1+0.2 | 0.30000000000000004 (double 语义) | 0.30000000000000004 | System.Double | PASS |
| postgres | numeric | negative-zero | -0.0 符号可识别往返 | -0 | System.Double | PASS |
| postgres | temporal | col-1 | 时间值往返并保留亚秒/时区信息 | 2026-03-01 05:45:30.1231230 Kind=Utc Kind=Utc | System.DateTime | PASS |
| postgres | temporal | col-2 | 时间值往返并保留亚秒/时区信息 | 2026-03-01 13:45:30.1230000 Kind=Unspecified Kind=Unspecified | System.DateTime | PASS |
| postgres | temporal | col-3 | 时间值往返并保留亚秒/时区信息 | 2026/3/1 | System.DateOnly | PASS |
| postgres | temporal | col-4 | 时间值往返并保留亚秒/时区信息 | 13:45 | System.TimeOnly | PASS |
| postgres | unicode | emoji-zwj | len 75 byte-identical | len 75 hash=DABACB19C621 | System.String | PASS |
| postgres | unicode | cjk | len 12 byte-identical | len 12 hash=1C65F81DD7FE | System.String | PASS |
| postgres | unicode | rtl | len 9 byte-identical | len 9 hash=5FDD1AFB5CEF | System.String | PASS |
| postgres | unicode | spaces | len 24 byte-identical | len 24 hash=2EF763CA2F4F | System.String | PASS |
| postgres | unicode | quote-backslash | len 27 byte-identical | len 27 hash=AC8AAA4E1CD7 | System.String | PASS |
| postgres | unicode | long-4000 | len 4000 byte-identical | len 4000 hash=ADE784A367A1 | System.String | PASS |
| postgres | unicode | long-65535 | len 65535 byte-identical | len 65535 hash=7F244D686F19 | System.String | PASS |
| postgres | null | null-vs-empty-vs-zero | NULL / '' / 0 三态可区分 | a=null:True b=empty:True c=zero:True | null | PASS |
| postgres | null | csv-null-token | CSV 中 NULL 落 NULL 标记、空串落空字段、0 落 0，三态可区分 | a,b,c\nNULL,,0\n |  | PASS |
| postgres | pk | composite-metadata | 复合主键两列被识别为 PK | pk=[k1,k2] |  | PASS |
| postgres | pk | no-pk-table | 无主键表可读；编辑定位被 Core 层拒绝 | pk columns=0 |  | PASS |
| postgres | pk | identity-rowversion-xmin | 自增/identity、rowversion/xmin 并发列下编辑提交 | 待桌面空闲补测 |  | SKIP |
| postgres | error | syntax | 分类合理且消息为驱动原文 | kind=Syntax message=syntax error at or near "where" |  | PASS |
| postgres | error | missing-table | 分类合理且消息为驱动原文 | kind=Syntax message=relation "de_edge_nope_xyz" does not exist |  | PASS |
| postgres | error | unique-conflict | 分类合理且消息为驱动原文 | kind=Constraint message=duplicate key value violates unique constraint "de_edge_uq_code_key" |  | PASS |
| postgres | error | permission-denied | 权限拒绝被映射 Permission | 环境限制：探针账号为库 owner/超管，无法触发授权不足 |  | LIMIT |
| postgres | error | timeout | 查询超时映射 Timeout | 环境/映射限制：仅 MSSQL 将 -2 映射 Timeout；PG 57014→Cancelled，MySQL/SQLite 无超时分支 |  | LIMIT |
| mysql | lob | text-small | unicode text byte-identical | string[75] emoji=👨‍💻 🌍 CJK=中文测试 RTL=שלום עולם sp… | System.String | PASS |
| mysql | lob | blob-8mb | byte[8000000] sha256 match | byte[8000000] sha256=35ED18BEE3FB05D317C18F556F90CEFFB9B0A4605FA8912D63D80540A7654C48 | System.Byte[] | PASS |
| mysql | lob | text-1mb | string[1000000] sha256 match | string[1000000] prefix-中文-klmnopqrstuvwxyzabcdefghijklmn… | System.String | PASS |
| mysql | lob | grid-truncate-view | 网格截断后可查看全文/导出完整（UI） | 待桌面空闲补测 |  | SKIP |
| mysql | binary | control-bytes | byte[12] 00 0A EF BB BF 41 00 42 C4 E3 BA C3 | 00 0A EF BB BF 41 00 42 C4 E3 BA C3 | System.Byte[] | PASS |
| mysql | binary | grid-no-crash | 网格不崩、不静默显空白（UI） | 待桌面空闲补测 |  | SKIP |
| mysql | numeric | high-precision | 高精度数字往返不丢位 | 12345678901234567.123456789000 | System.Decimal | PASS |
| mysql | numeric | double-0.1+0.2 | 0.30000000000000004 (double 语义) | 0.30000000000000004 | System.Double | PASS |
| mysql | numeric | negative-zero | -0.0 符号可识别往返 | 0 | System.Double | LIMIT |
| mysql | temporal | col-1 | 时间值往返并保留亚秒/时区信息 | 2026-03-01 13:45:30.1230000 Kind=Unspecified Kind=Unspecified | System.DateTime | PASS |
| mysql | temporal | col-2 | 时间值往返并保留亚秒/时区信息 | 2026-03-01 13:45:30.1230000 Kind=Unspecified Kind=Unspecified | System.DateTime | PASS |
| mysql | temporal | col-3 | 时间值往返并保留亚秒/时区信息 | 13:45:30.1230000 | System.TimeSpan | PASS |
| mysql | unicode | emoji-zwj | len 75 byte-identical | len 75 hash=DABACB19C621 | System.String | PASS |
| mysql | unicode | cjk | len 12 byte-identical | len 12 hash=1C65F81DD7FE | System.String | PASS |
| mysql | unicode | rtl | len 9 byte-identical | len 9 hash=5FDD1AFB5CEF | System.String | PASS |
| mysql | unicode | spaces | len 24 byte-identical | len 24 hash=2EF763CA2F4F | System.String | PASS |
| mysql | unicode | quote-backslash | len 27 byte-identical | len 27 hash=AC8AAA4E1CD7 | System.String | PASS |
| mysql | unicode | long-4000 | len 4000 byte-identical | len 4000 hash=ADE784A367A1 | System.String | PASS |
| mysql | unicode | long-65535 | len 65535 byte-identical | len 65535 hash=7F244D686F19 | System.String | PASS |
| mysql | null | null-vs-empty-vs-zero | NULL / '' / 0 三态可区分 | a=null:True b=empty:True c=zero:True | null | PASS |
| mysql | null | csv-null-token | CSV 中 NULL 落 NULL 标记、空串落空字段、0 落 0，三态可区分 | a,b,c\nNULL,,0\n |  | PASS |
| mysql | pk | composite-metadata | 复合主键两列被识别为 PK | pk=[k1,k2] |  | PASS |
| mysql | pk | no-pk-table | 无主键表可读；编辑定位被 Core 层拒绝 | pk columns=0 |  | PASS |
| mysql | pk | identity-rowversion-xmin | 自增/identity、rowversion/xmin 并发列下编辑提交 | 待桌面空闲补测 |  | SKIP |
| mysql | error | syntax | 分类合理且消息为驱动原文 | kind=Syntax message=You have an error in your SQL syntax; check the manual that corresponds to your MySQL server version for the right syntax to use near 'where (' at line 1 |  | PASS |
| mysql | error | missing-table | 分类合理且消息为驱动原文 | kind=Syntax message=Table 'datasurf_probe.de_edge_nope_xyz' doesn't exist |  | PASS |
| mysql | error | unique-conflict | 分类合理且消息为驱动原文 | kind=Constraint message=Duplicate entry 'dup' for key 'de_edge_uq.code' |  | PASS |
| mysql | error | permission-denied | 权限拒绝被映射 Permission | 环境限制：探针账号为库 owner/超管，无法触发授权不足 |  | LIMIT |
| mysql | error | timeout | 查询超时映射 Timeout | 环境/映射限制：仅 MSSQL 将 -2 映射 Timeout；PG 57014→Cancelled，MySQL/SQLite 无超时分支 |  | LIMIT |
| sqlserver | lob | text-small | unicode text byte-identical | string[75] emoji=👨‍💻 🌍 CJK=中文测试 RTL=שלום עולם sp… | System.String | PASS |
| sqlserver | lob | blob-8mb | byte[8000000] sha256 match | byte[8000000] sha256=35ED18BEE3FB05D317C18F556F90CEFFB9B0A4605FA8912D63D80540A7654C48 | System.Byte[] | PASS |
| sqlserver | lob | text-1mb | string[1000000] sha256 match | string[1000000] prefix-中文-klmnopqrstuvwxyzabcdefghijklmn… | System.String | PASS |
| sqlserver | lob | grid-truncate-view | 网格截断后可查看全文/导出完整（UI） | 待桌面空闲补测 |  | SKIP |
| sqlserver | binary | control-bytes | byte[12] 00 0A EF BB BF 41 00 42 C4 E3 BA C3 | 00 0A EF BB BF 41 00 42 C4 E3 BA C3 | System.Byte[] | PASS |
| sqlserver | binary | grid-no-crash | 网格不崩、不静默显空白（UI） | 待桌面空闲补测 |  | SKIP |
| sqlserver | numeric | high-precision | 高精度数字往返不丢位 | 12345678901234567.1234567890 | System.Decimal | PASS |
| sqlserver | numeric | double-0.1+0.2 | 0.30000000000000004 (double 语义) | 0.30000000000000004 | System.Double | PASS |
| sqlserver | numeric | negative-zero | -0.0 符号可识别往返 | -0 | System.Double | PASS |
| sqlserver | temporal | col-1 | 时间值往返并保留亚秒/时区信息 | 2026-03-01 13:45:30.1233333 Kind=Unspecified Kind=Unspecified | System.DateTime | PASS |
| sqlserver | temporal | col-2 | 时间值往返并保留亚秒/时区信息 | 2026-03-01 13:45:30.1230000 +08:00 | System.DateTimeOffset | PASS |
| sqlserver | unicode | emoji-zwj | len 75 byte-identical | len 75 hash=DABACB19C621 | System.String | PASS |
| sqlserver | unicode | cjk | len 12 byte-identical | len 12 hash=1C65F81DD7FE | System.String | PASS |
| sqlserver | unicode | rtl | len 9 byte-identical | len 9 hash=5FDD1AFB5CEF | System.String | PASS |
| sqlserver | unicode | spaces | len 24 byte-identical | len 24 hash=2EF763CA2F4F | System.String | PASS |
| sqlserver | unicode | quote-backslash | len 27 byte-identical | len 27 hash=AC8AAA4E1CD7 | System.String | PASS |
| sqlserver | unicode | long-4000 | len 4000 byte-identical | len 4000 hash=ADE784A367A1 | System.String | PASS |
| sqlserver | unicode | long-65535 | len 65535 byte-identical | len 65535 hash=7F244D686F19 | System.String | PASS |
| sqlserver | null | null-vs-empty-vs-zero | NULL / '' / 0 三态可区分 | a=null:True b=empty:True c=zero:True | null | PASS |
| sqlserver | null | csv-null-token | CSV 中 NULL 落 NULL 标记、空串落空字段、0 落 0，三态可区分 | a,b,c\nNULL,,0\n |  | PASS |
| sqlserver | pk | composite-metadata | 复合主键两列被识别为 PK | pk=[k1,k2] |  | PASS |
| sqlserver | pk | no-pk-table | 无主键表可读；编辑定位被 Core 层拒绝 | pk columns=0 |  | PASS |
| sqlserver | pk | identity-rowversion-xmin | 自增/identity、rowversion/xmin 并发列下编辑提交 | 待桌面空闲补测 |  | SKIP |
| sqlserver | error | syntax | 分类合理且消息为驱动原文 | kind=Syntax message=Incorrect syntax near the keyword 'where'. |  | PASS |
| sqlserver | error | missing-table | 分类合理且消息为驱动原文 | kind=Syntax message=Invalid object name 'de_edge_nope_xyz'. |  | PASS |
| sqlserver | error | unique-conflict | 分类合理且消息为驱动原文 | kind=Constraint message=Violation of UNIQUE KEY constraint 'UQ__de_edge___357D4CF9CA2710B5'. Cannot insert duplicate key in object 'dbo.de_edge_uq'. The duplicate key value is (dup). The statement has been terminated. |  | PASS |
| sqlserver | error | permission-denied | 权限拒绝被映射 Permission | 环境限制：探针账号为库 owner/超管，无法触发授权不足 |  | LIMIT |
| sqlserver | error | timeout | 查询超时映射 Timeout | 环境/映射限制：仅 MSSQL 将 -2 映射 Timeout；PG 57014→Cancelled，MySQL/SQLite 无超时分支 |  | LIMIT |
| sqlite | lob | text-small | unicode text byte-identical | string[75] emoji=👨‍💻 🌍 CJK=中文测试 RTL=שלום עולם sp… | System.String | PASS |
| sqlite | lob | blob-8mb | byte[8000000] sha256 match | byte[8000000] sha256=35ED18BEE3FB05D317C18F556F90CEFFB9B0A4605FA8912D63D80540A7654C48 | System.Byte[] | PASS |
| sqlite | lob | text-1mb | string[1000000] sha256 match | string[1000000] prefix-中文-klmnopqrstuvwxyzabcdefghijklmn… | System.String | PASS |
| sqlite | lob | grid-truncate-view | 网格截断后可查看全文/导出完整（UI） | 待桌面空闲补测 |  | SKIP |
| sqlite | binary | control-bytes | byte[12] 00 0A EF BB BF 41 00 42 C4 E3 BA C3 | 00 0A EF BB BF 41 00 42 C4 E3 BA C3 | System.Byte[] | PASS |
| sqlite | binary | grid-no-crash | 网格不崩、不静默显空白（UI） | 待桌面空闲补测 |  | SKIP |
| sqlite | numeric | high-precision | 高精度数字往返不丢位 | 12345678901234568 | System.Int64 | LIMIT |
| sqlite | numeric | double-0.1+0.2 | 0.30000000000000004 (double 语义) | 0.30000000000000004 | System.Double | PASS |
| sqlite | numeric | negative-zero | -0.0 符号可识别往返 | 0 | System.Double | LIMIT |
| sqlite | temporal | col-1 | 时间值往返并保留亚秒/时区信息 | string[10] 2026-03-01 | System.String | PASS |
| sqlite | temporal | col-2 | 时间值往返并保留亚秒/时区信息 | string[32] 2026-03-01 13:45:30.123456+08:00 | System.String | PASS |
| sqlite | unicode | emoji-zwj | len 75 byte-identical | len 75 hash=DABACB19C621 | System.String | PASS |
| sqlite | unicode | cjk | len 12 byte-identical | len 12 hash=1C65F81DD7FE | System.String | PASS |
| sqlite | unicode | rtl | len 9 byte-identical | len 9 hash=5FDD1AFB5CEF | System.String | PASS |
| sqlite | unicode | spaces | len 24 byte-identical | len 24 hash=2EF763CA2F4F | System.String | PASS |
| sqlite | unicode | quote-backslash | len 27 byte-identical | len 27 hash=AC8AAA4E1CD7 | System.String | PASS |
| sqlite | unicode | long-4000 | len 4000 byte-identical | len 4000 hash=ADE784A367A1 | System.String | PASS |
| sqlite | unicode | long-65535 | len 65535 byte-identical | len 65535 hash=7F244D686F19 | System.String | PASS |
| sqlite | null | null-vs-empty-vs-zero | NULL / '' / 0 三态可区分 | a=null:True b=empty:True c=zero:True | null | PASS |
| sqlite | null | csv-null-token | CSV 中 NULL 落 NULL 标记、空串落空字段、0 落 0，三态可区分 | a,b,c\nNULL,,0\n |  | PASS |
| sqlite | pk | composite-metadata | 复合主键两列被识别为 PK | pk=[k1,k2] |  | PASS |
| sqlite | pk | no-pk-table | 无主键表可读；编辑定位被 Core 层拒绝 | pk columns=0 |  | PASS |
| sqlite | pk | identity-rowversion-xmin | 自增/identity、rowversion/xmin 并发列下编辑提交 | 待桌面空闲补测 |  | SKIP |
| sqlite | error | syntax | 分类合理且消息为驱动原文 | kind=Syntax message=SQLite Error 1: 'near "where": syntax error'. |  | PASS |
| sqlite | error | missing-table | 分类合理且消息为驱动原文 | kind=Syntax message=SQLite Error 1: 'no such table: de_edge_nope_xyz'. |  | PASS |
| sqlite | error | unique-conflict | 分类合理且消息为驱动原文 | kind=Constraint message=SQLite Error 19: 'UNIQUE constraint failed: de_edge_uq.code'. |  | PASS |
| sqlite | error | permission-denied | 权限拒绝被映射 Permission | 环境限制：探针账号为库 owner/超管，无法触发授权不足 |  | LIMIT |
| sqlite | error | timeout | 查询超时映射 Timeout | 环境/映射限制：仅 MSSQL 将 -2 映射 Timeout；PG 57014→Cancelled，MySQL/SQLite 无超时分支 |  | LIMIT |
