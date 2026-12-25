$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
    dotnet run --project .\Demo\TeamDemo.csproj -- install
    if ($LASTEXITCODE -ne 0) { throw "Demo setup failed." }
    $name=(Get-Content .\Demo\target.local -Raw).Trim()
    if($name -cnotmatch '^HotelDemo_[A-F0-9]{12}$'){throw 'Invalid demo database'}
    dotnet run --project .\App_Source\HotelReservation\HotelReservation.csproj -- --preview $name
} finally {
    Pop-Location
}
