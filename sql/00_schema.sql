-- sql/00_schema.sql
-- Slice 2 schema: three schemas, one PostgreSQL instance.
-- The bounded contexts are enforced at the schema level; cross-schema FKs are forbidden.

DROP SCHEMA IF EXISTS adopters CASCADE;
DROP SCHEMA IF EXISTS medical CASCADE;
DROP SCHEMA IF EXISTS animals CASCADE;

CREATE SCHEMA animals;
CREATE SCHEMA medical;
CREATE SCHEMA adopters;

-- ------------------------------------------------------------------
-- animals schema: shelters + animals
-- ------------------------------------------------------------------
CREATE TABLE animals.shelters (
    id       SERIAL PRIMARY KEY,
    name     VARCHAR(255) NOT NULL,
    location VARCHAR(255) NOT NULL
);

CREATE TABLE animals.animals (
    id              SERIAL PRIMARY KEY,
    name            VARCHAR(255) NOT NULL,
    species         VARCHAR(255) NOT NULL,
    microchip_code  VARCHAR(100) NOT NULL,
    status          VARCHAR(50)  NOT NULL DEFAULT 'Available',
    shelter_id      INT NOT NULL REFERENCES animals.shelters(id)
);

-- ------------------------------------------------------------------
-- medical schema: medical records. animal_id is a plain integer
-- pointing into animals.animals(id) BUT there is no FK constraint
-- because the bounded contexts are independent at the service level.
-- ------------------------------------------------------------------
CREATE TABLE medical.medical_records (
    id          SERIAL PRIMARY KEY,
    animal_id   INT NOT NULL,
    disease     VARCHAR(255) NOT NULL,
    treatment   VARCHAR(255) NOT NULL,
    visit_date  TIMESTAMP NOT NULL
);

-- ------------------------------------------------------------------
-- adopters schema: adopters + adoption transactions
-- ------------------------------------------------------------------
CREATE TABLE adopters.adopters (
    id    SERIAL PRIMARY KEY,
    name  VARCHAR(255) NOT NULL,
    email VARCHAR(255) NOT NULL
);

CREATE TABLE adopters.adoptions (
    id            SERIAL PRIMARY KEY,
    animal_id     INT NOT NULL,    -- soft reference to animals.animals
    adopter_id    INT NOT NULL REFERENCES adopters.adopters(id),
    adoption_date TIMESTAMP NOT NULL
);
