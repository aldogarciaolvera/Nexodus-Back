<#
.SYNOPSIS
    Sube los 162 GIFs animados y 162 miniaturas WebP de estiramientos al bucket S3 de Nexodus.
.EXAMPLE
    .\upload-stretching-s3.ps1 -BucketName "mi-bucket-nexodus"
    .\upload-stretching-s3.ps1 -BucketName "mi-bucket-nexodus" -EndpointUrl "https://s3.us-east-1.amazonaws.com"
#>
param(
    [Parameter(Mandatory = $true)]
    [string]$BucketName,

    [string]$SourceDir = "C:\Users\Wall2\.gemini\antigravity\brain\ee978787-f7a7-479f-95e4-642f86a8f440\scratch\stretching-media\stretching",

    [string]$EndpointUrl = ""
)

if (-not (Test-Path $SourceDir)) {
    Write-Error "No se encontro el directorio origen: $SourceDir"
    exit 1
}

$awsCmd = Get-Command aws -ErrorAction SilentlyContinue
if (-not $awsCmd) {
    Write-Error "AWS CLI no esta instalado o no esta en PATH. Instalalo o sube manualmente la carpeta '$SourceDir' a s3://$BucketName/stretching/"
    exit 1
}

$argsList = @(
    "s3", "sync", $SourceDir, "s3://$BucketName/stretching/",
    "--cache-control", "public, max-age=31536000, immutable"
)

if (-not [string]::IsNullOrWhiteSpace($EndpointUrl)) {
    $argsList += @("--endpoint-url", $EndpointUrl)
}

Write-Host "Subiendo archivos de estiramiento a s3://$BucketName/stretching/ ..." -ForegroundColor Cyan
& aws @argsList
if ($LASTEXITCODE -ne 0) {
    Write-Error "Fallo la subida a S3 (exit code $LASTEXITCODE)."
    exit $LASTEXITCODE
}
Write-Host "Subida completada exitosamente." -ForegroundColor Green
