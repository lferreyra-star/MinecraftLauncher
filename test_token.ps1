$fillInput = 'protocol=https`nhost=github.com`n`n'
$prevEap = $ErrorActionPreference
$ErrorActionPreference = 'Continue'
$credOutput = $fillInput | git credential fill 2>$null
$ErrorActionPreference = $prevEap
$tokenLine = $credOutput | Where-Object { $_ -like 'password=*' } | Select-Object -First 1
if (-not [string]::IsNullOrWhiteSpace($tokenLine)) {
    $token = $tokenLine.Substring('password='.Length)
    Write-Host "Token found: length $($token.Length)"
} else {
    Write-Host 'No token found'
}