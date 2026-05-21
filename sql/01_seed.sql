-- sql/01_seed.sql
SELECT setseed(0.42);

INSERT INTO animals.shelters (name, location)
SELECT 'Shelter #' || i, 'City-' || (i % 10)
FROM generate_series(1, 50) AS g(i);

INSERT INTO animals.animals (name, species, microchip_code, status, shelter_id)
SELECT
    'Animal-' || i,
    (ARRAY['Dog', 'Cat', 'Rabbit', 'Bird', 'Hamster'])[1 + (i % 5)],
    'MC-' || lpad(i::text, 8, '0'),
    'Available',
    1 + (i % 50)
FROM generate_series(1, 5000) AS g(i);

INSERT INTO medical.medical_records (animal_id, disease, treatment, visit_date)
SELECT
    1 + (i % 5000),
    (ARRAY['Parvovirus', 'Distemper', 'Rabies', 'Kennel Cough', 'Heartworm'])[1 + (i % 5)],
    'Treatment-' || i,
    NOW() - (i || ' days')::INTERVAL
FROM generate_series(1, 1000) AS g(i);

INSERT INTO adopters.adopters (name, email)
SELECT 'Adopter-' || i, 'adopter' || i || '@example.com'
FROM generate_series(1, 500) AS g(i);

INSERT INTO adopters.adoptions (animal_id, adopter_id, adoption_date)
SELECT
    1 + (i % 5000),
    1 + (i % 500),
    NOW() - (i || ' hours')::INTERVAL
FROM generate_series(1, 200) AS g(i);

ANALYZE animals.shelters;
ANALYZE animals.animals;
ANALYZE medical.medical_records;
ANALYZE adopters.adopters;
ANALYZE adopters.adoptions;
