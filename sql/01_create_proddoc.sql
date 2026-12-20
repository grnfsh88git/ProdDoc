/* ============================================================
   ProdDoc: baza dokumentacji uruchomienia automatyzacji
   Skrypt można uruchomić wielokrotnie (sprawdza, czy obiekt istnieje).
   Uruchom w SSMS najpierw na instancji TESTOWEJ.
   Uprawnienia dla puli IIS: osobny skrypt 02_grant_apppool.sql.
   ============================================================ */

IF DB_ID(N'ProdDoc') IS NULL
    CREATE DATABASE ProdDoc;
GO

USE ProdDoc;
GO

/* ---------- Słownik: peryferia (nowy, własny) ----------
   Name jest nvarchar, nie nchar: bez dopełniania spacjami.
   IsActive pozwala ukryć pozycję bez kasowania (stare wpisy ją zachowają). */
IF OBJECT_ID(N'dbo.Peripherals', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Peripherals
    (
        Id       int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Peripherals PRIMARY KEY,
        Name     nvarchar(50)      NOT NULL,
        IsActive bit               NOT NULL CONSTRAINT DF_Peripherals_IsActive DEFAULT (1),
        CONSTRAINT UQ_Peripherals_Name UNIQUE (Name)
    );
END
GO

/* ---------- Nagłówek wpisu dokumentacji ----------
   Status: 0 = roboczy (autozapis), 1 = zapisany.
   CreatedAt = data i godzina dodania wpisu (czas serwera). Autora nie zapisujemy.
   WorksWithRobot: 1 = z robotem, 0 = bez robota, NULL = nie wybrano.
                   NULL jest TRZECIM stanem, nie zerem: w szkicu oznacza "jeszcze nie wybrano",
                   w starych zapisanych wpisach (sprzed tej opcji) "brak danych".
                   Dlatego kolumna nie ma DEFAULT (0): domyślne "bez robota" byłoby fałszywą odpowiedzią.
                   Zapisany wpis (Status = 1) musi mieć wybór. Dla baz, które już istnieją: sql/03. */
IF OBJECT_ID(N'dbo.Documentations', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Documentations
    (
        Id             int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Documentations PRIMARY KEY,
        CreatedAt      datetime2(0)      NOT NULL CONSTRAINT DF_Documentations_CreatedAt DEFAULT (SYSDATETIME()),
        Status         tinyint           NOT NULL CONSTRAINT DF_Documentations_Status DEFAULT (0),
        WorksWithRobot bit               NULL,
        CONSTRAINT CK_Documentations_Status CHECK (Status IN (0, 1)),
        CONSTRAINT CK_Documentations_RobotChoice CHECK (Status = 0 OR WorksWithRobot IS NOT NULL)
    );
END
GO

/* ---------- Pozycje wpisu ----------
   Section: 1 Wtryskarka, 2 Robot, 3 Forma, 4 Chwytak, 5 Peryferia, 6 Parametry wtryskarki.
   SourceKey   = klucz ze słownika jako tekst (ID wtryskarki, ID chwytaka, Numer formy, ID peryferii).
                 Dla robota NULL, bo w źródle robot nie ma ID.
   DisplayName = KOPIA nazwy z chwili zapisu. Wpis zachowa sens, nawet gdy ktoś
                 zmieni nazwę w słowniku (to jak data na etykiecie, nie odnośnik do tablicy).
   PhotoFileName = nazwa pliku względem folderu głównego ze zdjęciami (z appsettings.json).
                   Samą nazwę trzymamy celowo, żeby przeniesienie folderu nie wymagało UPDATE w bazie. */
IF OBJECT_ID(N'dbo.DocumentationItems', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.DocumentationItems
    (
        Id              int IDENTITY(1,1) NOT NULL CONSTRAINT PK_DocumentationItems PRIMARY KEY,
        DocumentationId int               NOT NULL,
        Section         tinyint           NOT NULL,
        SortOrder       smallint          NOT NULL CONSTRAINT DF_DocItems_SortOrder DEFAULT (0),
        SourceKey       nvarchar(100)     NULL,
        DisplayName     nvarchar(400)     NULL,
        Note            nvarchar(2000)    NULL,
        PhotoFileName   nvarchar(260)     NULL,
        PhotoSizeBytes  int               NULL,

        CONSTRAINT FK_DocItems_Documentations FOREIGN KEY (DocumentationId)
            REFERENCES dbo.Documentations (Id) ON DELETE CASCADE,
        CONSTRAINT CK_DocItems_Section CHECK (Section BETWEEN 1 AND 6),
        -- Parametry wtryskarki (6): tylko zdjęcie, bez uwag i bez wyboru ze słownika.
        CONSTRAINT CK_DocItems_ParamsNoNote CHECK (Section <> 6 OR Note IS NULL),
        -- Pozostałe sekcje muszą mieć wybraną wartość.
        CONSTRAINT CK_DocItems_NameRequired CHECK (Section = 6 OR DisplayName IS NOT NULL)
    );

    CREATE INDEX IX_DocItems_DocumentationId ON dbo.DocumentationItems (DocumentationId);

    -- Wtryskarka, robot, forma i parametry: najwyżej jedna pozycja na wpis.
    CREATE UNIQUE INDEX UX_DocItems_SingleSections
        ON dbo.DocumentationItems (DocumentationId, Section)
        WHERE Section IN (1, 2, 3, 6);
END
GO

/* ---------- Dane przykładowe: peryferia ----------
   TO SĄ PRZYKŁADY. Zamień na swoje (INSERT/UPDATE ręcznie, bez ekranu admina).
   Skasuj poniższy INSERT, jeśli wolisz zacząć od pustej listy. */
INSERT INTO dbo.Peripherals (Name)
SELECT v.Name
FROM (VALUES (N'Przenośnik taśmowy'),
             (N'Termostat formy'),
             (N'Stacja pakowania'),
             (N'Suszarka granulatu'),
             (N'Chłodnia / chiller')) AS v(Name)
WHERE NOT EXISTS (SELECT 1 FROM dbo.Peripherals p WHERE p.Name = v.Name);
GO
