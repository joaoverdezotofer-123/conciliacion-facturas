-- Migración 2026-11-10: modo de la decisión de derivación.
-- 'Individual' = decisión sobre una factura; 'Lote' = decisión desde la bandeja de derivación.
-- Las filas anteriores quedan como 'Individual' (valor por defecto). Idempotente.
IF COL_LENGTH('ErrorAreaDerivations', 'DecisionMode') IS NULL
BEGIN
    ALTER TABLE [ErrorAreaDerivations]
        ADD [DecisionMode] NVARCHAR(20) NOT NULL
        CONSTRAINT [DF_ErrorAreaDerivations_DecisionMode] DEFAULT 'Individual';
END
