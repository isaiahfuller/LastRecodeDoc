# Set Working Directory
Split-Path $MyInvocation.MyCommand.Path | Push-Location
[Environment]::CurrentDirectory = $PWD

Remove-Item "$env:RELOADEDIIMODS/LastRecodeDoc/*" -Force -Recurse
dotnet publish "./LastRecodeDoc.csproj" -c Release -o "$env:RELOADEDIIMODS/LastRecodeDoc" /p:OutputPath="./bin/Release" /p:ReloadedILLink="true"

# Restore Working Directory
Pop-Location