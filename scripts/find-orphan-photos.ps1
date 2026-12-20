<#
 Raport plikow zdjec, do ktorych nie odwoluje sie zaden wiersz w bazie ProdDoc (osierocone).
 Domyslnie TYLKO wypisuje. Kasuje dopiero z przelacznikiem -Delete.
 Pomija pliki mlodsze niz 1 dzien: zdjecie moze byc dopiero w trakcie wypelniania formularza.
 Uzycie:  .\find-orphan-photos.ps1            (raport)
          .\find-orphan-photos.ps1 -Delete    (kasowanie)
#>
param(
    [string]$Root = 'C:\ProdDoc\Zdjecia',
    [string]$Server = 'JPC25',
    [switch]$Delete
)

# Nazwy plikow uzywane w bazie (w bazie sa ze '/', na dysku ze '\').
$used = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
$cn = New-Object System.Data.SqlClient.SqlConnection "Server=$Server;Database=ProdDoc;Trusted_Connection=True;TrustServerCertificate=True"
$cn.Open()
try {
    $cmd = $cn.CreateCommand()
    $cmd.CommandText = 'SELECT PhotoFileName FROM dbo.DocumentationItems WHERE PhotoFileName IS NOT NULL'
    $reader = $cmd.ExecuteReader()
    while ($reader.Read()) { [void]$used.Add($reader.GetString(0).Replace('/', '\')) }
    $reader.Close()
}
finally { $cn.Close() }

$rootFull = (Resolve-Path $Root).Path.TrimEnd('\')
$cutoff = (Get-Date).AddDays(-1)

$orphans = Get-ChildItem -Path $rootFull -Recurse -File |
    Where-Object { $_.LastWriteTime -lt $cutoff } |
    Where-Object { -not $used.Contains($_.FullName.Substring($rootFull.Length + 1)) }

$orphans | ForEach-Object { $_.FullName }
Write-Host "Osierocone pliki: $(@($orphans).Count)"

if ($Delete -and $orphans) {
    $orphans | Remove-Item -Force
    Write-Host 'Skasowano.'
}
