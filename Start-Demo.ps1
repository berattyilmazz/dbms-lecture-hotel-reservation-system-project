$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
$previous=$env:HOTEL_DB_CONNECTION
try {
    dotnet run --project .\Demo\TeamDemo.csproj -- install
    if ($LASTEXITCODE -ne 0) { throw "Demo setup failed." }
    $name=(Get-Content .\Demo\target.local -Raw).Trim()
    if($name -cnotmatch '^HotelDemo_[A-F0-9]{12}$'){throw 'Invalid demo database'}
    $env:HOTEL_DB_CONNECTION="Server=(localdb)\MSSQLLocalDB;Database=$name;Integrated Security=True;TrustServerCertificate=True;"
    dotnet run --project .\App_Source\HotelReservation\HotelReservation.csproj
} finally {
    $env:HOTEL_DB_CONNECTION=$previous
    Pop-Location
}
