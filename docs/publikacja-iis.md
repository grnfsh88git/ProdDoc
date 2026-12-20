# Publikacja ProdDoc na IIS (Windows Server 2019, JPC25)

Wszystko na jednej maszynie: IIS, SQL Server, zdjęcia. Polecenia uruchamiaj w **wierszu poleceń jako administrator**
(PowerShell tam, gdzie zaznaczono). Adres docelowy: `http://JPC25:8080`.

## 1. Funkcje Windows (raz)

PowerShell:

```powershell
Install-WindowsFeature Web-Server, Web-WebSockets, Web-Mgmt-Console
```

`Web-WebSockets` jest **obowiązkowe**: bez niego Blazor Server przechodzi na wolniejszy tryb zastępczy albo się nie łączy.

## 2. .NET 10 Hosting Bundle (raz)

1. Pobierz **.NET 10 Hosting Bundle** ze strony dotnet.microsoft.com (Download → .NET 10 → "Hosting Bundle") i zainstaluj.
2. Jeśli brakuje, doinstaluj **Microsoft Visual C++ Redistributable x64 (2015-2022)**. Wymaga go biblioteka obrazów (SkiaSharp).
3. Zrestartuj IIS:

```bat
iisreset
```

## 3. Folder aplikacji, zdjęcia, kopia, logi (raz)

```bat
mkdir C:\inetpub\ProdDoc
mkdir C:\ProdDoc\Zdjecia
mkdir C:\ProdDoc\Kopia
mkdir C:\ProdDoc\Logi
```

## 4. Pula aplikacji i strona (raz)

```bat
%windir%\system32\inetsrv\appcmd add apppool /name:ProdDoc /managedRuntimeVersion: /managedPipelineMode:Integrated
%windir%\system32\inetsrv\appcmd set apppool /apppool.name:ProdDoc /processModel.idleTimeout:00:00:00 /startMode:AlwaysRunning /recycling.periodicRestart.time:00:00:00
%windir%\system32\inetsrv\appcmd add site /name:ProdDoc /physicalPath:C:\inetpub\ProdDoc /bindings:http/*:8080:
%windir%\system32\inetsrv\appcmd set app "ProdDoc/" /applicationPool:ProdDoc
```

Co to robi: pula bez zarządzanego kodu (to aplikacja .NET), bez usypiania po 20 minutach bezczynności
i bez automatycznego recyklingu co 29 godzin. Oba domyślne zachowania zrywają połączenia Blazora w środku pracy.
Jeśli chcesz nocny restart pamięci: IIS Manager → Pule aplikacji → ProdDoc → Recykling → Określone godziny (np. 03:00).

## 5. Uprawnienia do folderów (po utworzeniu puli)

```bat
icacls C:\inetpub\ProdDoc /grant "IIS APPPOOL\ProdDoc:(OI)(CI)RX"
icacls C:\ProdDoc /grant "IIS APPPOOL\ProdDoc:(OI)(CI)M"
```

Pierwsze: pula czyta aplikację. Drugie: pula zapisuje zdjęcia i logi (`M` = modyfikacja).

## 6. Uprawnienia w SQL (po utworzeniu puli)

W SSMS na JPC25 uruchom `sql/02_grant_apppool.sql`. Wcześniej `sql/01_create_proddoc.sql`, jeśli bazy `ProdDoc` jeszcze nie ma.
Baza `ProdDoc` już istnieje, ale powstała przed polem "praca z robotem": uruchom `sql/03_add_works_with_robot.sql` (patrz krok 8, kolejność).

## 7. Zapora

```bat
netsh advfirewall firewall add rule name="ProdDoc 8080" dir=in action=allow protocol=TCP localport=8080
```

## 8. Publikacja (przy każdej aktualizacji)

Na swoim komputerze, w katalogu repo:

```bat
dotnet publish ProdDoc.Web\ProdDoc.Web.csproj -c Release -o publish
```

Skopiuj zawartość folderu `publish` na serwer do `C:\inetpub\ProdDoc`. Przy aktualizacji **najpierw zatrzymaj aplikację**,
żeby pliki nie były zablokowane: wrzuć na serwer do `C:\inetpub\ProdDoc` pusty plik `app_offline.htm`, skopiuj pliki,
a potem **usuń** `app_offline.htm`. Użytkownicy zobaczą w tym czasie stronę techniczną.

**Aktualizacja z polem "praca z robotem" (skrypt `03`): kolejność ma znaczenie.** Nowy kod bez kolumny w bazie przestaje działać
(`Invalid column name`), a stary kod po dodaniu ograniczenia nie zapisze wpisu (nie zna kolumny, więc zapis końcowy odpada na `CHECK`).
Zrób to w jednym oknie, bez przerw:

1. Wrzuć `app_offline.htm` do `C:\inetpub\ProdDoc`.
2. W SSMS uruchom `sql/03_add_works_with_robot.sql` (skrypt można powtarzać; najpierw sprawdź go na instancji testowej).
3. Skopiuj pliki z `publish`.
4. Usuń `app_offline.htm`.

Stare zapisane wpisy zostają z `NULL` i na liście pokazują "brak danych". Wpisy robocze sprzed zmiany wymuszą wybór przy zapisie końcowym.

Publikacja nie nadpisuje `C:\ProdDoc\Zdjecia`, bo leży poza folderem aplikacji. Ustawienia produkcyjne edytujesz
w `C:\inetpub\ProdDoc\appsettings.json` na serwerze (przy kolejnej publikacji plik zostanie nadpisany,
więc nie kopiuj `appsettings.json`, jeśli zmieniałeś go na serwerze).

## 9. Kopia zdjęć

Skopiuj `scripts\backup-photos.cmd` do `C:\ProdDoc\` i utwórz zadanie (raz):

```bat
schtasks /Create /TN "ProdDoc kopia zdjec" /TR "C:\ProdDoc\backup-photos.cmd" /SC DAILY /ST 02:00 /RU SYSTEM /RL HIGHEST
```

Próba od razu: `schtasks /Run /TN "ProdDoc kopia zdjec"`, potem sprawdź `C:\ProdDoc\kopia.log`.
Kopia leży na tym samym dysku co zdjęcia. Kiedy pojawi się inny dysk lub udział sieciowy, zmień `DST` w skrypcie.

## 10. Sprawdzenie po wdrożeniu

1. Na serwerze otwórz `http://localhost:8080`: strona się ładuje, listy mają dane.
2. Na telefonie w Wi-Fi zakładowym otwórz `http://JPC25:8080`. Jeśli telefon nie znajduje nazwy, użyj pełnej nazwy
   z domeną (np. `jpc25.nazwadomeny.local`) albo adresu IP. Android często nie dopisuje sufiksu domeny do krótkiej nazwy.
3. Przejdź listę kontrolną z README (aparat, wznowienie wpisu, zapis).
4. Sprawdź, że powstał plik `C:\ProdDoc\Logi\proddoc-RRRRMMDD.log` i że zdjęcie leży w `C:\ProdDoc\Zdjecia\RRRR-MM\`.

## 11. Gdy coś nie działa

| Objaw | Przyczyna i działanie |
|---|---|
| HTTP 500.30 / 500.19 przy otwarciu strony | Aplikacja nie wystartowała. Zajrzyj do `C:\ProdDoc\Logi` (jeśli nie ma pliku, w Podglądzie zdarzeń → Aplikacja). Typowo: błąd w `appsettings.json` albo brak Hosting Bundle. Awaryjnie w `C:\inetpub\ProdDoc\web.config` ustaw `stdoutLogEnabled="true"` i utwórz folder `logs`. |
| 502.5 | Brak Hosting Bundle .NET 10 albo nie zrobiono `iisreset` po instalacji. |
| Strona się ładuje, ale "Trwa ponowne łączenie" | Brak funkcji WebSocket (krok 1) albo zapora blokuje port 8080. |
| Listy pokazują błąd pobierania | Brak loginu w SQL (krok 6), zatrzymany SQL, albo pula nie istniała w momencie tworzenia loginu. Szczegóły w logu. |
| W logu: `Login failed for user 'DOMENA\JPC25$'` | SQL widzi połączenie jako konto maszyny, a nie konto puli. Utwórz w SQL login dla `[DOMENA\JPC25$]` zamiast `[IIS APPPOOL\ProdDoc]` (te same uprawnienia jak w `02_grant_apppool.sql`). |
| Zdjęcie się nie zapisuje | Brak praw `Modify` do `C:\ProdDoc` (krok 5) albo brak miejsca na dysku C:. Szczegóły w logu. |
| Błąd przy przetwarzaniu każdego zdjęcia | Brak Visual C++ Redistributable x64 (krok 2). |
| Pula się wyłącza po kilku minutach | Sprawdź ustawienia z kroku 4 (`idleTimeout`, `startMode`). |
