-- DataSurf 迁移脚本
-- 源库：datasurf_probe_src
-- 目标库：datasurf_probe_dst
-- 方言：sqlite
-- 生成时间：2026-12-07 02:40:01 +08:00
-- 差异摘要：ADD 1 · ALTER 0 · DROP 0

begin;
-- ── ADD ──
create table "ds_st_sync" (
    "id" INTEGER,
    "note" TEXT
);
commit;
