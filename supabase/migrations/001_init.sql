-- Migration: 001_init
-- Cycle 1.1 — Core schema (REFACTOR)
-- Creates all domain tables, FKs (explicit ON DELETE), CHECK constraints,
-- nullability, defaults, indexes, helper function, and updated_at triggers
-- required to pass the 98 pgTAP assertions in supabase/tests/001_init_test.sql.

create extension if not exists pgcrypto;

-- Custom updated_at trigger function — uses clock_timestamp() so updated_at
-- advances even within a single transaction. moddatetime extension uses
-- now() (transaction-start) which collapses insert+update inside one tx to
-- the same timestamp; clock_timestamp() is wall-clock and always moves forward.

-- ============================================================
-- organisations
-- ============================================================

create table organisations (
  id         uuid        primary key default gen_random_uuid(),
  name       text        not null,
  created_at timestamptz default now()
);

-- ============================================================
-- profiles
-- One row per Supabase auth user.  id is a FK to auth.users (managed by
-- Supabase); cross-schema FK tested at migration time, not via pgTAP has_fk.
-- ============================================================

create table profiles (
  id     uuid primary key references auth.users on delete cascade,
  org_id uuid references organisations on delete set null,
  role   text check (role in ('admin','reviewer')) default 'reviewer'
);

-- ============================================================
-- ballot_templates
-- Reusable ballot structure owned by an organisation.
-- ============================================================

create table ballot_templates (
  id          uuid        primary key default gen_random_uuid(),
  org_id      uuid        references organisations on delete restrict,
  name        text        not null,
  description text,
  created_at  timestamptz default now()
);

-- ============================================================
-- categories
-- Voting fields on a ballot template.
-- required_group: null = any candidate eligible
--                 text = candidate must have this tag in groups[]
--
-- template_id uses ON DELETE RESTRICT (not CASCADE) so that a template
-- cannot be deleted while categories still reference it.  This aligns with
-- elections.template_id RESTRICT and avoids an impossible cascade chain
-- where a template delete would cascade to categories but be blocked by
-- ballot_cells.category_id RESTRICT.
-- ============================================================

create table categories (
  id             uuid    primary key default gen_random_uuid(),
  template_id    uuid    not null references ballot_templates on delete restrict,
  title          text    not null,
  required_group text,              -- free-text tag e.g. 'M', 'Sedan'; null = unrestricted
  display_order  int     not null,
  required       bool    default true
);

-- ============================================================
-- elections
-- Live instance of a ballot template.
-- group_policy: strict   = pre-filter candidates before OCR
--               permissive = all sent; group mismatch → NeedsReview
-- ============================================================

create table elections (
  id           uuid        primary key default gen_random_uuid(),
  org_id       uuid        not null references organisations    on delete restrict,
  template_id  uuid        not null references ballot_templates on delete restrict,
  name         text        not null,
  status       text        check (status in ('draft','active','closed'))       default 'draft',
  group_policy text        check (group_policy in ('strict','permissive'))     default 'strict',
  created_at   timestamptz default now(),
  updated_at   timestamptz default now()
);

-- ============================================================
-- candidates
-- Valid ballot values (teachers, cars, people, etc.).
-- groups:  free-text eligibility tags e.g. {'M'}, {'Sedan'}, {}.
--          null or empty = eligible for all categories.
-- aliases: alternate spellings used by fuzzy matching.
-- ============================================================

create table candidates (
  id          uuid    primary key default gen_random_uuid(),
  election_id uuid    not null references elections on delete cascade,
  full_name   text    not null,
  groups      text[]  default '{}',   -- nullable; null = eligible everywhere
  aliases     text[]  default '{}',
  updated_at  timestamptz default now()
);

-- ============================================================
-- ballots
-- One row per physical ballot image submitted for OCR.
-- ============================================================

create table ballots (
  id            uuid        primary key default gen_random_uuid(),
  election_id   uuid        not null references elections on delete cascade,
  image_url     text        not null,
  status        text        check (status in ('queued','processing','done','error')) default 'queued',
  error_message text,
  created_at    timestamptz default now(),
  updated_at    timestamptz default now()
);

-- ============================================================
-- ballot_cells
-- One row per (ballot × category) pair produced by OCR.
--
-- rosak_reason values (set only when status = 'rosak'):
--   group_violation — strict-mode candidate written but candidate's groups
--                     do not satisfy category.required_group; OR permissive
--                     mode matched a candidate whose groups violate it.
--   no_match        — handwriting did not match any eligible candidate
--                     above confidence threshold; reviewer must resolve.
--   illegible       — OCR could not read the cell at all (scribbles,
--                     crossing-out, blank-but-not-empty smudges).
--   empty_required  — cell is empty but the category is marked required.
--   multi_name      — more than one distinct candidate name written in
--                     the cell; reviewer must pick one or mark rosak.
--
-- rosak_reason_matches_status: rosak rows MUST have rosak_reason;
-- non-rosak rows MUST NOT have rosak_reason.
-- ============================================================

create table ballot_cells (
  id                    uuid         primary key default gen_random_uuid(),
  ballot_id             uuid         not null references ballots    on delete cascade,
  category_id           uuid         not null references categories on delete restrict,
  raw_ocr_text          text,
  suggested_candidate_id uuid        references candidates on delete set null,
  confidence            numeric(4,3) check (confidence is null or confidence between 0 and 1),
  status                text         check (status in ('accepted','needs_review','rosak'))
                                       not null default 'needs_review',
  rosak_reason          text         check (rosak_reason in
                                       ('group_violation','no_match','illegible',
                                        'empty_required','multi_name')),
  override_candidate_id uuid         references candidates on delete set null,
  override_by           uuid         references profiles   on delete set null,
  override_at           timestamptz,
  updated_at            timestamptz  default now(),
  constraint rosak_reason_matches_status check (
    (status = 'rosak') = (rosak_reason is not null)
  )
);

-- ============================================================
-- audit_log
-- Immutable record of every state change to a ballot cell.
-- Append-only: no updated_at needed.
-- ============================================================

create table audit_log (
  id                bigserial    primary key,
  cell_id           uuid         not null references ballot_cells on delete cascade,
  actor_id          uuid         references profiles     on delete set null,
  action            text         not null
                                   check (action in (
                                     'auto_accepted','auto_rosak','overridden',
                                     'confirmed_rosak','review_accepted')),
  from_candidate_id uuid         references candidates on delete set null,
  to_candidate_id   uuid         references candidates on delete set null,
  notes             text,
  created_at        timestamptz  default now()
);

-- ============================================================
-- categories updated_at
-- Added after audit_log so the column order is explicit.
-- ============================================================

alter table categories add column updated_at timestamptz default now();

-- ============================================================
-- updated_at trigger function + triggers
-- Applied to tables that mutate post-insert.
-- audit_log is append-only; organisations and ballot_templates are low-churn;
-- profiles is Supabase-managed.  All five high-churn tables are covered.
-- ============================================================

create or replace function set_updated_at()
returns trigger
language plpgsql
as $$
begin
  new.updated_at = clock_timestamp();
  return new;
end;
$$;

create trigger set_elections_updated_at
  before update on elections
  for each row execute function set_updated_at();

create trigger set_candidates_updated_at
  before update on candidates
  for each row execute function set_updated_at();

create trigger set_ballots_updated_at
  before update on ballots
  for each row execute function set_updated_at();

create trigger set_ballot_cells_updated_at
  before update on ballot_cells
  for each row execute function set_updated_at();

create trigger set_categories_updated_at
  before update on categories
  for each row execute function set_updated_at();

-- ============================================================
-- candidate_eligible_for_category(candidate_id, category_id) → bool
--
-- Returns true when a candidate is eligible to appear in a category.
-- Eligibility rules (in order of short-circuit evaluation):
--   1. category.required_group IS NULL → any candidate is eligible
--   2. candidate.groups IS NULL        → eligible everywhere (null = unrestricted)
--   3. cardinality(candidate.groups) = 0 → empty array = eligible everywhere
--      NOTE: cardinality() is used instead of array_length(arr, 1) because
--      array_length returns NULL for empty arrays, which would break the check.
--   4. candidate.groups @> ARRAY[required_group] → group tag present → eligible
-- ============================================================

create or replace function candidate_eligible_for_category(
  p_candidate_id uuid,
  p_category_id  uuid
) returns boolean
language sql stable as $$
  select
    c.required_group is null
    or cand.groups is null
    or cardinality(cand.groups) = 0
    or cand.groups @> array[c.required_group]
  from candidates cand
  cross join categories c
  where cand.id = p_candidate_id
    and c.id    = p_category_id
$$;

-- ============================================================
-- Indexes
-- ============================================================

-- GIN with default array_ops operator class — supports @> containment for eligibility filter
create index on candidates   using gin (groups);
-- GIN with default array_ops operator class — supports @> containment for eligibility filter
create index on candidates   using gin (aliases);

create index on ballot_cells (ballot_id, status);
create index on ballot_cells (category_id);
create index on ballots      (election_id, status);
create index on candidates   (election_id);

-- Review queue hot path (Phase 4.5): list cells in a ballot still needing review.
-- Partial index = smaller, faster than scanning full (ballot_id, status) tuple set.
create index ballot_cells_needs_review_idx
  on ballot_cells (ballot_id)
  where status = 'needs_review';

-- Audit trail lookup by cell (Phase 4.5 review queue history pane).
create index on audit_log (cell_id);

-- "Who did what, latest first" admin view (Phase 4 corrections log).
create index on audit_log (actor_id, created_at desc);

-- Categories list rendered in UI order (Phase 4 template editor + review queue).
create index on categories (template_id, display_order);
