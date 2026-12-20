/* ============================================================
   Uprawnienia dla puli aplikacji IIS "ProdDoc".
   Uruchom w SSMS na JPC25, PO utworzeniu puli w IIS
   (konto IIS APPPOOL\ProdDoc istnieje dopiero od tego momentu).
   Skrypt można uruchamiać wielokrotnie.
   ============================================================ */

USE master;
GO
IF SUSER_ID(N'IIS APPPOOL\ProdDoc') IS NULL
    CREATE LOGIN [IIS APPPOOL\ProdDoc] FROM WINDOWS;
GO

/* Własna baza: odczyt i zapis (aplikacja zapisuje tu wpisy dokumentacji). */
USE ProdDoc;
GO
IF USER_ID(N'IIS APPPOOL\ProdDoc') IS NULL
    CREATE USER [IIS APPPOOL\ProdDoc] FOR LOGIN [IIS APPPOOL\ProdDoc];
ALTER ROLE db_datareader ADD MEMBER [IIS APPPOOL\ProdDoc];
ALTER ROLE db_datawriter ADD MEMBER [IIS APPPOOL\ProdDoc];
GO

/* Baza istniejąca: tylko SELECT i tylko na trzech tabelach słownikowych.
   Reszta bazy (przezbrojenia, Identity itd.) pozostaje niedostępna dla tej aplikacji. */
USE raporty;
GO
IF USER_ID(N'IIS APPPOOL\ProdDoc') IS NULL
    CREATE USER [IIS APPPOOL\ProdDoc] FOR LOGIN [IIS APPPOOL\ProdDoc];
GRANT SELECT ON dbo.lista_wtryskarek TO [IIS APPPOOL\ProdDoc];
GRANT SELECT ON dbo.FORMY            TO [IIS APPPOOL\ProdDoc];
GRANT SELECT ON dbo.art              TO [IIS APPPOOL\ProdDoc];
GO
