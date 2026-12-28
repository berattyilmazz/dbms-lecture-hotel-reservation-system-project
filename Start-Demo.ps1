# -Admin: set a demo Admin password and open the normal login screen.
param([switch]$Admin)
$ErrorActionPreference='Stop'
$previous=$env:HOTEL_DB_CONNECTION
Push-Location $PSScriptRoot
try {
    dotnet run --project .\Demo\TeamDemo.csproj -- install
    if ($LASTEXITCODE -ne 0) { throw "Demo setup failed." }
    $name=(Get-Content .\Demo\target.local -Raw).Trim()
    if($name -cnotmatch '^HotelDemo_[A-F0-9]{12}$'){throw 'Invalid demo database'}
    if ($Admin) {
        dotnet run --project .\Demo\TeamDemo.csproj -- admin
        if ($LASTEXITCODE -ne 0) { throw "Admin password was not set." }
        $env:HOTEL_DB_CONNECTION="Server=(localdb)\MSSQLLocalDB;Database=$name;Integrated Security=True;TrustServerCertificate=True;"
        dotnet run --project .\App_Source\HotelReservation\HotelReservation.csproj
    } else {
        dotnet run --project .\App_Source\HotelReservation\HotelReservation.csproj -- --preview $name
    }
} finally {
    $env:HOTEL_DB_CONNECTION=$previous
    Pop-Location
}
