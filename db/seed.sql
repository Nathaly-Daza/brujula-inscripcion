-- db/seed.sql
-- Carga N contactos de ejemplo con sus autorizaciones.
-- Para volumen real (1.8M contactos / 4.6M autorizaciones), cambiar @Total a 1800000.
-- Aviso: 1.8M tarda varias horas en un contenedor local. Para pruebas usar 1000-10000.

USE BrujulaDb;
GO

SET NOCOUNT ON;

DECLARE @Total INT = 1000;
DECLARE @i INT = 0;
DECLARE @BatchSize INT = 1000;

WHILE @i < @Total
BEGIN
    DECLARE @j INT = 0;
    WHILE @j < @BatchSize AND @i < @Total
    BEGIN
        DECLARE @correo NVARCHAR(254) = CONCAT('seed', @i, '@ejemplo.com');
        DECLARE @ciudad NVARCHAR(50) =
            CASE @i % 6
                WHEN 0 THEN 'Bogotá'
                WHEN 1 THEN 'Medellín'
                WHEN 2 THEN 'Cali'
                WHEN 3 THEN 'Barranquilla'
                WHEN 4 THEN 'Bucaramanga'
                ELSE 'Otra'
            END;

        INSERT INTO Contacto (Nombre, Correo, CorreoNormalizado, Celular, Ciudad, CreadoUtc)
        VALUES (CONCAT('Usuario Seed ', @i), @correo, LOWER(@correo),
                CASE WHEN @i % 2 = 0 THEN '3001234567' ELSE NULL END,
                @ciudad, DATEADD(MINUTE, -@i, GETUTCDATE()));

        DECLARE @cid INT = SCOPE_IDENTITY();

        INSERT INTO Autorizacion (ContactoId, Canal, Tipo, VersionPolitica, Campana, Origen, FechaUtc)
        VALUES (@cid, 'correo', 'otorga', 'PTD-2026-03', 'BF-2026', 'landing', GETUTCDATE());

        IF @i % 2 = 0
            INSERT INTO Autorizacion (ContactoId, Canal, Tipo, VersionPolitica, Campana, Origen, FechaUtc)
            VALUES (@cid, 'whatsapp', 'otorga', 'PTD-2026-03', 'BF-2026', 'landing', GETUTCDATE());

        SET @i = @i + 1;
        SET @j = @j + 1;
    END
    PRINT CONCAT('Insertados: ', @i);
END;
GO