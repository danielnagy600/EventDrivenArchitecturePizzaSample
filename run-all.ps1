# Elindítja az infrastruktúrát és minden szolgáltatást külön ablakban.
# Két Kitchen példány indul, hogy látszódjon a "competing consumers" viselkedés.

docker compose up -d
dotnet build

$services = @(
    'PizzaTracker.OrderApi',
    'PizzaTracker.Kitchen',
    'PizzaTracker.Kitchen',
    'PizzaTracker.Delivery',
    'PizzaTracker.Audit'
)

foreach ($service in $services) {
    Start-Process pwsh -ArgumentList '-NoExit', '-Command', "`$Host.UI.RawUI.WindowTitle = '$service'; dotnet run --no-build --project src/$service"
}

Write-Host "Felület:        http://localhost:5080"
Write-Host "RabbitMQ admin: http://localhost:15673  (guest / guest)"
