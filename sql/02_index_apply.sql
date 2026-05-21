-- sql/02_index_apply.sql
CREATE INDEX IF NOT EXISTS idx_medical_records_disease
    ON medical.medical_records(disease);
ANALYZE medical.medical_records;
