-- DataSurf 左侧结构树/数据页自检用的演示数据。
-- 可重复执行：表用 IF NOT EXISTS，数据只在为空时插入。

begin;

create table if not exists demo_customer (
    id          bigserial primary key,
    name        text        not null,
    email       text        not null unique,
    tier        text        not null default 'basic',
    created_at  timestamptz not null default now()
);

create table if not exists demo_order (
    id           bigserial primary key,
    customer_id  bigint        not null references demo_customer (id) on delete cascade,
    amount       numeric(12,2) not null check (amount >= 0),
    status       text          not null default 'new',
    created_at   timestamptz   not null default now()
);

create table if not exists demo_event (
    id           bigserial primary key,
    customer_id  bigint      references demo_customer (id) on delete set null,
    kind         text        not null,
    payload      jsonb       not null default '{}'::jsonb,
    at           timestamptz not null default now()
);

create index if not exists idx_demo_order_customer on demo_order (customer_id);
create index if not exists idx_demo_event_kind_at on demo_event (kind, at desc);

create or replace view v_demo_order_summary as
select c.id as customer_id,
       c.name,
       count(o.id) as order_count,
       coalesce(sum(o.amount), 0) as total_amount
from demo_customer c
left join demo_order o on o.customer_id = c.id
group by c.id, c.name;

insert into demo_customer (name, email, tier)
select '演示客户 ' || lpad(n::text, 2, '0'),
       'demo' || n || '@example.test',
       case when n % 5 = 0 then 'vip' else 'basic' end
from generate_series(1, 24) as n
on conflict (email) do nothing;

insert into demo_order (customer_id, amount, status)
select c.id,
       round((40 + (c.id * 17 + n * 23) % 460)::numeric, 2),
       (array['new', 'paid', 'shipped', 'done'])[1 + (n % 4)]
from demo_customer c
cross join generate_series(1, 3) as n
where not exists (select 1 from demo_order);

insert into demo_event (customer_id, kind, payload, at)
select c.id,
       (array['login', 'view', 'cart', 'pay'])[1 + (n % 4)],
       jsonb_build_object('seq', n, 'source', 'seed'),
       now() - (n || ' minutes')::interval
from demo_customer c
cross join generate_series(1, 5) as n
where not exists (select 1 from demo_event);

commit;
