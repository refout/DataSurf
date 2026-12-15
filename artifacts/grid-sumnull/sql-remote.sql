-- #45 远端三方言样本表与 ORDER BY（采集门控 DS_GRID_SUMNULL=1）
create table ds_null_probe(a int, b varchar(64), c int)
insert into ds_null_probe(a,b,c) values
(3,'apple',10),(null,'banana',20),(1,null,30),(2,'cherry',null),(null,null,50)

-- ORDER BY a ASC, b ASC
select a, b, c from ds_null_probe order by a asc, b asc
-- ORDER BY a DESC, b DESC
select a, b, c from ds_null_probe order by a desc, b desc

-- PostgreSQL PostgreSQL 19.0 (Debian 19.0-2.pgdg13+1) on x86_64-pc-linux-gnu, compiled by gcc (Debian 14.2.0-19) 14.2.0, 64-bit @ 10.0.0.10:54322
-- ASC,ASC: (1, NULL, 30)  (2, cherry, NULL)  (3, apple, 10)  (NULL, banana, 20)  (NULL, NULL, 50)
-- DESC,DESC: (NULL, NULL, 50)  (NULL, banana, 20)  (3, apple, 10)  (2, cherry, NULL)  (1, NULL, 30)

-- MySQL 8.4.13 @ 10.0.0.10:33307
-- ASC,ASC: (NULL, NULL, 50)  (NULL, banana, 20)  (1, NULL, 30)  (2, cherry, NULL)  (3, apple, 10)
-- DESC,DESC: (3, apple, 10)  (2, cherry, NULL)  (1, NULL, 30)  (NULL, banana, 20)  (NULL, NULL, 50)

-- SQL Server Microsoft SQL Server 2022 (RTM-CU27-GDR) (KB5129300) - 16.0.4315.2 (X64) 
	Oct 21 2026 13:09:05 
	Copyright (C) 2022 Microsoft Corporation
	Developer Edition (64-bit) on Linux (Ubuntu 22.04.5 LTS) <X64> @ 10.0.0.10:31433
-- ASC,ASC: (NULL, NULL, 50)  (NULL, banana, 20)  (1, NULL, 30)  (2, cherry, NULL)  (3, apple, 10)
-- DESC,DESC: (3, apple, 10)  (2, cherry, NULL)  (1, NULL, 30)  (NULL, banana, 20)  (NULL, NULL, 50)
