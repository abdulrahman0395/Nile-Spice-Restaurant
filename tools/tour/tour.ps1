# Retakes the screenshots and GIFs in docs/tour from a throwaway copy of the site, with sample guests and staff.
# Needs the .NET 10 SDK, SQL Server LocalDB, Node.js, and Python with Pillow (pip install pillow).
# Your own database and settings are never touched: the copy gets its own database, deleted at the end, and saves
# its emails to a folder instead of sending them.
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$name = 'NileSpiceTour_' + [guid]::NewGuid().ToString('N')
$work = Join-Path ([IO.Path]::GetTempPath()) $name
$site = $null

try {
    # Built into its own folder, so a copy of the site you have running doesn't lock the files.
    dotnet build "$root\src\NileSpice.Web" --artifacts-path "$work\build" -v q -nologo | Out-Host
    if ($LASTEXITCODE -ne 0) { throw 'The site did not build.' }

    $settings = @(
        "`"$work\build\bin\NileSpice.Web\debug\NileSpice.Web.dll`"",
        '--contentRoot', "`"$root\src\NileSpice.Web`"",
        '--environment', 'Development',
        '--urls', 'http://localhost:5399',
        "`"--ConnectionStrings:NileSpice=Server=(localdb)\MSSQLLocalDB;Database=$name;Trusted_Connection=True;TrustServerCertificate=True`"",
        '--Email:Host=', '--Email:QueueSeconds=3', "`"--Email:Folder=$work\mail`"", "`"--Photos:Folder=$work\photos`"", '--Logs:Folder=',
        '--FirstAdmin:Email=owner@nilespice.test', '--FirstAdmin:Password=Tour-Owner-2026!', '"--FirstAdmin:FullName=Hoda Mansour"')
    $site = Start-Process dotnet -ArgumentList ($settings -join ' ') -PassThru -WindowStyle Hidden

    $ready = $false
    for ($i = 0; $i -lt 120 -and -not $ready; $i++) {
        Start-Sleep -Seconds 1
        try { $ready = (Invoke-WebRequest 'http://localhost:5399/' -UseBasicParsing -TimeoutSec 5).StatusCode -eq 200 } catch { }
    }
    if (-not $ready) { throw 'The site did not start on port 5399.' }

    Push-Location $PSScriptRoot
    try {
        if (-not (Test-Path node_modules)) {
            npm install --no-audit --no-fund
            npx playwright install chromium
        }
        $env:TOUR_MAIL = "$work\mail"
        node run.mjs
        if ($LASTEXITCODE -ne 0) { throw 'The tour stopped with an error.' }
        python make_gifs.py
    }
    finally {
        Pop-Location
    }
}
finally {
    if ($site -and -not $site.HasExited) { Stop-Process -Id $site.Id -Force }
    sqlcmd -S '(localdb)\MSSQLLocalDB' -Q "IF DB_ID('$name') IS NOT NULL BEGIN ALTER DATABASE [$name] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [$name]; END" | Out-Null
    Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue
}
