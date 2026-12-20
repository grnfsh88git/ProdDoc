# ProdDoc

Aplikacja webowa do dokumentowania uruchomienia automatyzacji produkcyjnej: wtryskarka, robot, forma, chwytaki,
peryferia, parametry. Cel: kolejna osoba może przeprowadzić przezbrojenie i uruchomienie bez udziału osoby, która
brała udział w pierwszym uruchomieniu. Używana głównie na telefonach z Androidem w sieci zakładowej.

## Technologie

| Obszar | Wybór |
|---|---|
| Platforma | .NET 10 (LTS), Visual Studio 2026 |
| UI | Blazor Server (interaktywny serwer, bez prerenderingu) + MudBlazor |
| Dane | Entity Framework Core + SQL Server, Windows Authentication |
| Zdjęcia | pliki JPEG na dysku (zmniejszane przez SkiaSharp), w bazie tylko nazwa pliku |
| Logi | Serilog do pliku |
| Hosting | IIS, Windows Server 2019 |
| Testy | xUnit, EF InMemory |

Dlaczego EF Core: struktura jest relacyjna (wpis → pozycje), EF mapuje ją wygodniej niż ręczny kod w Dapperze,
a szybkości Dappera tu nie potrzebujemy. Schemat pisany jest ręcznie w SQL, EF go tylko mapuje (bez migracji).

Dlaczego Blazor Server: telefon jest tylko ekranem, a cała logika i połączenie z SQL siedzą na serwerze.
Nie ściąga paczki WebAssembly po Wi-Fi, a connection string i uprawnienia nigdy nie trafiają do przeglądarki.
Cena: wymaga stałego połączenia z serwerem (zasięg Wi-Fi przy maszynach).

## Szybki start (komputer programisty)

1. Zainstaluj **Visual Studio 2026** (workload "ASP.NET and web development") i **.NET 10 SDK**.
2. Rozpakuj paczkę (lub sklonuj repo) i otwórz plik `ProdDoc.slnx`.
3. W SSMS uruchom `sql/01_create_proddoc.sql` na **instancji testowej**. Dopisz własne peryferia (`INSERT INTO dbo.Peripherals`).
   Jeśli baza `ProdDoc` już istnieje (z wersji sprzed pola "praca z robotem"), uruchom zamiast tego `sql/03_add_works_with_robot.sql`.
4. Sprawdź `ProdDoc.Web/appsettings.json`:
   - `ConnectionStrings` (serwer i nazwy baz `ProdDoc` i `raporty`),
   - `Photos:RootPath` (folder musi być zapisywalny dla Twojego konta; w testach lokalnych możesz dać np. `C:\\ProdDoc\\Zdjecia`).
5. Na komputerze musi być dostęp do SQL Server na Twoim koncie Windows (login i prawa `SELECT` na `lista_wtryskarek`, `FORMY`, `art` w bazie `raporty` oraz odczyt i zapis w `ProdDoc`).
6. Uruchom projekt `ProdDoc.Web` (F5). Logi lokalne trafiają do `ProdDoc.Web/logs`.

Aparat działa na telefonie. W przeglądarce komputerowej przycisk "Dodaj zdjęcie" otworzy zwykły wybór pliku.

### Ten sam kod z linii poleceń

```bat
dotnet restore ProdDoc.slnx
dotnet build ProdDoc.slnx -c Release
dotnet test ProdDoc.slnx
dotnet run --project ProdDoc.Web
```

## Struktura repozytorium

| Folder | Zawartość |
|---|---|
| `ProdDoc.Web/Models` | Encje, enumy, modele formularza (`Forms`), rekordy do list (`DictionaryOptions`) |
| `ProdDoc.Web/Data` | `RaportyDbContext` (stara baza, tylko odczyt), `ProdDocDbContext` (własna baza) |
| `ProdDoc.Web/Services` | Cała logika: słowniki, zapis wpisów, walidacja, mapowanie; `Photos/` zdjęcia |
| `ProdDoc.Web/Components` | Strony i komponenty Razor. Bez bezpośredniego dostępu do bazy |
| `ProdDoc.Web/Extensions` | Rejestracja usług (`ServiceCollectionExtensions`), podgląd zdjęć |
| `ProdDoc.Tests` | Testy automatyczne |
| `sql/` | `01` tworzy bazę i tabele, `02` nadaje uprawnienia puli IIS, `03` dodaje kolumnę "praca z robotem" do istniejącej bazy |
| `scripts/` | Kopia zdjęć (`backup-photos.cmd`), raport osieroconych zdjęć (`find-orphan-photos.ps1`) |
| `docs/` | `publikacja-iis.md` |

## Baza danych

- Własna baza `ProdDoc`: tabele `Documentations` (wpis), `DocumentationItems` (pozycje wpisu), `Peripherals` (słownik peryferiów).
- Słowniki wtryskarek, form i chwytaków to **istniejące tabele** w bazie `raporty` (`lista_wtryskarek`, `FORMY`, `art`).
  Aplikacja tylko je czyta. Słowniki edytujesz ręcznie w SQL (INSERT/UPDATE), aplikacja nie ma ekranu administracyjnego.
- W `DocumentationItems` zapisujemy klucz słownika i **kopię nazwy z chwili zapisu**, więc stare wpisy zachowują sens po zmianie słownika.
- `Documentations.WorksWithRobot` (`bit NULL`): `1` = z robotem, `0` = bez robota, `NULL` = nie wybrano (szkic) albo **brak danych**
  (wpis sprzed tej opcji). Kolumna celowo nie ma `DEFAULT`, bo domyślne "bez robota" byłoby fałszywą odpowiedzią.
  Zapisany wpis musi mieć wybór (formularz i `CK_Documentations_RobotChoice`). Lista wpisów filtruje po tym polu,
  a wpisy bez danych widać tylko przy filtrze "Wszystkie".
- Kolumna z opisem formy w `FORMY` nazywa się `Nazwa   Opis formy` (3 spacje w środku). Mapowanie w `RaportyDbContext` musi się zgadzać co do znaku.

## Testy

```bat
dotnet test
```

albo w Visual Studio: *Test → Run All Tests*. Testy nie wymagają SQL Server (EF InMemory) ani telefonu.
Nie sprawdzają ograniczeń SQL (CHECK, indeksy) ani obrotu zdjęć według EXIF: to sprawdzasz ręcznie (lista poniżej).

## Lista kontrolna na telefonie (Android)

| # | Co zrobić | Czego oczekiwać |
|---|---|---|
| 1 | Otwórz stronę | Cztery listy się ładują, bez błędów w ramce |
| 2 | Wtryskarka: wpisz `stk 900` | Lista zawęża się, po wyborze pod spodem pojawia się robot |
| 3 | "Dodaj zdjęcie" | Od razu otwiera się aparat. Po zdjęciu miniatura, po chwili "Zapisano roboczo" |
| 4 | Zdjęcie w pionie, w poziomie i jedno z "Z pamięci" | Wszystkie proste (test obrotu EXIF) |
| 5 | Wyjdź do innej aplikacji na minutę i wróć | Formularz bez zmian |
| 6 | Zamknij kartę i otwórz stronę ponownie | "Wznowiono wpis roboczy", dane i zdjęcia na miejscu |
| 7 | Zmień wtryskarkę na inną z innym robotem | Robot się zmienia, jego zdjęcie i uwagi znikają |
| 8 | "Zapisz wpis" bez formy | Ramka z komunikatem nad przyciskiem |
| 9 | Wybierz formę i zapisz | "Zapisano wpis nr X", czysty formularz |
| 10 | Wyłącz Wi-Fi w trakcie pracy i włącz po minucie | Ponowne połączenie i powrót do tego samego stanu |
| 11 | Zatrzymaj SQL na instancji testowej i odśwież | Komunikat z przyciskiem "Spróbuj ponownie", bez białego ekranu |
| 12 | Nowy wpis: w karcie "2. Robot" zobacz "Praca z robotem" | Żaden przycisk nie jest zaznaczony |
| 13 | "Zapisz wpis" bez wyboru | Komunikat pod przyciskami i na liście błędów; wpis się nie zapisuje |
| 14 | Wybierz "Bez robota", odśwież stronę | "Wznowiono wpis roboczy", wybór na miejscu |
| 15 | Wtryskarka bez robota w słowniku + "Z robotem" | Żółte ostrzeżenie, zapis nadal możliwy |
| 16 | Lista wpisów: Filtry → Z robotem / Bez robota / Wszystkie | Lista zawęża się; licznik "Filtry (1)"; stare wpisy ("brak danych") tylko przy "Wszystkie" |
| 17 | Wpis nr X (szczegóły) | Pod datą: "Praca z robotem: Z robotem / Bez robota / brak danych" |

## Publikacja

Krok po kroku: [docs/publikacja-iis.md](docs/publikacja-iis.md).

## Repozytorium GitHub

```bat
git init
git add .
git commit -m "ProdDoc: pierwsza wersja"
git branch -M main
git remote add origin https://github.com/TWOJE-KONTO/ProdDoc.git
git push -u origin main
```

Plik `.gitignore` jest w paczce. Jeśli wolisz pełny wzorzec Microsoftu: `dotnet new gitignore --force`.

## Kopia zdjęć

`scripts/backup-photos.cmd` kopiuje nowe i zmienione zdjęcia z `C:\ProdDoc\Zdjecia` do `C:\ProdDoc\Kopia` (bez kasowania w kopii).
Zadanie w Harmonogramie zadań: patrz `docs/publikacja-iis.md`, krok 9. Kopia na tym samym dysku nie chroni przed awarią dysku.

## Jak dodać nową sekcję formularza

1. `Models/DocumentationSection.cs`: nowa wartość na końcu enuma, z kolejnym numerem (istniejących nie zmieniaj).
2. SQL: poszerz ograniczenie `CK_DocItems_Section` (zakres numerów) i, jeśli sekcja może wystąpić tylko raz we wpisie, filtr indeksu `UX_DocItems_SingleSections`.
3. `Models/Forms/DocumentationForm.cs`: nowe pole `FormItem` albo lista.
4. `Services/DocumentationMapper.cs`: dopisz sekcję w `ToItems` i `ToForm`.
5. `Services/DocumentationFormValidator.cs`: reguły, jeśli są.
6. `Components/Pages/NewEntry.razor`: nowy `ItemCard` (i `LookupField`, jeśli wybór ze słownika).
7. Testy w `ProdDoc.Tests/Services`.

Parametry wtryskarki są zarezerwowane jako sekcja 6 (na razie tylko zdjęcie). Gdy dojdą pola parametrów, dodaj kolumny do `DocumentationItems` albo osobną tabelę i rozszerz mapper.

## Znane ograniczenia (świadome)

- Bez logowania i bez zapisu autora: każdy w sieci zakładowej, kto zna adres, może dodać wpis.
- Zapisane wpisy można przeglądać (`/wpisy`), ale nie edytować: zapisanego wpisu nie można zmienić z aplikacji.
- Porzucone wpisy robocze (status 0) zostają w bazie i są sprzątane ręcznie w SQL.
- Zdjęcia i ich kopia leżą na jednym dysku.
- Wysyłanie dużych zdjęć przez Blazor Server bywa wolne na słabym Wi-Fi. Limit rozmiaru zmienia `Photos:MaxUploadBytes`.
- Wersje pakietów NuGet w `.csproj` są "z gwiazdką" (najnowsza stabilna z linii). Po pierwszym udanym buildzie warto je przypiąć.
