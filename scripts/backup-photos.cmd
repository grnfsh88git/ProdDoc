@echo off
rem Kopia zdjec: nowe i zmienione pliki z folderu glownego do folderu kopii.
rem BEZ /MIR: plik skasowany w glownym NIE znika z kopii (ochrona przed pomylka).
rem Sciezki zmienisz tu, gdy kopia pojedzie na inny dysk lub udzial sieciowy.
set SRC=C:\ProdDoc\Zdjecia
set DST=C:\ProdDoc\Kopia

robocopy "%SRC%" "%DST%" /E /XF *.tmp /R:2 /W:5 /NP /NDL /LOG+:C:\ProdDoc\kopia.log

rem Robocopy: kody 0-7 = sukces (rozne kombinacje skopiowano/pominieto), 8 i wiecej = blad.
if %ERRORLEVEL% GEQ 8 (exit /b 1) else (exit /b 0)
