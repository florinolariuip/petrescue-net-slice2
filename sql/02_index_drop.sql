-- sql/02_index_drop.sql
DROP INDEX IF EXISTS medical.idx_medical_records_disease;
ANALYZE medical.medical_records;
