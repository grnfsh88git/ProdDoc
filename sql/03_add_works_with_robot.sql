/* ============================================================
   ProdDoc: wybór "praca z robotem" w nagłówku wpisu.
   Dla baz ProdDoc utworzonych PRZED tą zmianą (świeża baza z 01_create_proddoc.sql ma to już w tabeli).
   Skrypt można uruchamiać wielokrotnie (sprawdza, czy obiekt istnieje).
   Uruchom w SSMS najpierw na instancji TESTOWEJ.

   WAŻNE: uruchom go w tym samym oknie wdrożenia co nowa wersja aplikacji
   (patrz docs/publikacja-iis.md). Nowa aplikacja bez kolumny nie zadziała (Invalid column name),
   a stara aplikacja po dodaniu ograniczenia nie zapisze wpisu (nie zna tej kolumny).

   Wartości: 1 = z robotem, 0 = bez robota, NULL = nie wybrano (szkic) albo "brak danych" (stary wpis).
   ============================================================ */

USE ProdDoc;
GO

/* Kolumna: bit, dopuszcza NULL, BEZ DEFAULT. Stare wiersze zostają z NULL, czyli "brak danych". */
IF COL_LENGTH(N'dbo.Documentations', N'WorksWithRobot') IS NULL
    ALTER TABLE dbo.Documentations ADD WorksWithRobot bit NULL;
GO

/* Zapisany wpis (Status = 1) musi mieć wybór. WITH NOCHECK: stare, już zapisane wpisy z NULL
   zostają bez zmian (ograniczenie pilnuje tylko nowych i zmienianych wierszy).
   Osobna paczka (GO wyżej): kolumna musi już istnieć, zanim ograniczenie się do niej odwoła. */
IF OBJECT_ID(N'dbo.CK_Documentations_RobotChoice', N'C') IS NULL
    ALTER TABLE dbo.Documentations WITH NOCHECK
        ADD CONSTRAINT CK_Documentations_RobotChoice CHECK (Status = 0 OR WorksWithRobot IS NOT NULL);
GO
