# Set Working Directory
Split-Path $MyInvocation.MyCommand.Path | Push-Location
[Environment]::CurrentDirectory = $PWD

Remove-Item "$env:RELOADEDIIMODS/LastRecodeAP/*" -Force -Recurse
dotnet publish "./LastRecodeAP.csproj" -c Release -o "$env:RELOADEDIIMODS/LastRecodeAP" /p:OutputPath="./bin/Release" /p:ReloadedILLink="true"

# Restore Working Directory
Pop-Location