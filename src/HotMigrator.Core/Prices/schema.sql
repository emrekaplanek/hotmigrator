CREATE SCHEMA IF NOT EXISTS price_tracking;
CREATE TABLE IF NOT EXISTS price_tracking.matches (
 id uuid PRIMARY KEY, variant_id uuid NOT NULL REFERENCES public.catalog_variants(variant_id),
 market text NOT NULL CHECK(market IN ('Turkey','Guide')), source text NOT NULL, url text NOT NULL,
 evidence jsonb NOT NULL, status text NOT NULL CHECK(status IN ('Pending','Approved','NotFound','Uncertain','SourceError')),
 approved boolean NOT NULL DEFAULT false, rejected boolean NOT NULL DEFAULT false,
 approved_identity text, message text NOT NULL DEFAULT '', checked_at timestamptz NOT NULL,
 UNIQUE(variant_id,market,url));
CREATE TABLE IF NOT EXISTS price_tracking.market_checks (
 variant_id uuid NOT NULL REFERENCES public.catalog_variants(variant_id), market text NOT NULL CHECK(market IN ('Turkey','Guide')),
 status text NOT NULL CHECK(status IN ('Pending','Approved','NotFound','Uncertain','SourceError')), checked_at timestamptz NOT NULL, message text NOT NULL,
 PRIMARY KEY(variant_id,market));
CREATE TABLE IF NOT EXISTS price_tracking.observations (
 id uuid PRIMARY KEY, match_id uuid NOT NULL REFERENCES price_tracking.matches(id),
 variant_id uuid NOT NULL REFERENCES public.catalog_variants(variant_id), market text NOT NULL,
 price_kind text NOT NULL, currency text NOT NULL, amount numeric(16,4) NOT NULL CHECK(amount>0),
 source text NOT NULL, url text NOT NULL, observed_at timestamptz NOT NULL, mode text NOT NULL,
 observation_key text NOT NULL UNIQUE,
 CHECK((market='Turkey' AND price_kind='StoreOffer' AND currency='TRY') OR (market='Guide' AND price_kind='GuideValue' AND currency='USD')));
CREATE INDEX IF NOT EXISTS price_history_variant ON price_tracking.observations(variant_id,market,observed_at DESC);
