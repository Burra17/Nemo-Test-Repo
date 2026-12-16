# Hälsokontroll utifrån (vecka 6, spår B): samma väg som en användare tar, genom proxyn till api.
# Kör från din egen dator efter att timern på servern har kört:
#   powershell -File scripts/halsokontroll.ps1
#   powershell -File scripts/halsokontroll.ps1 -Url http://<VM:ens IP-adress>
param(
    [string]$Url = 'http://10.97.0.254'
)

# --fail: 4xx och 5xx räknas som fel. --retry: api behöver några sekunder på sig att starta.
curl.exe --fail --silent --show-error --retry 10 --retry-delay 5 --retry-all-errors "$Url/health"

if ($LASTEXITCODE -eq 0) {
    Write-Output "`n$(Get-Date -Format s) OK: $Url/health svarar 200"
    exit 0
}

Write-Output "$(Get-Date -Format s) NERE: $Url/health svarar inte 200 (curl avslutade med $LASTEXITCODE)"
exit 1
