$ErrorActionPreference = "Stop"
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8

$ftpUser = "Tri1997"
$ftpPass = "Tri@2804"
$ftpUrl  = "ftp://https://somee.com"
$connStr = "workstation id=VCCDBVCC.mssql.somee.com;packet size=4096;user id=Tri1997_SQLLogin_1;pwd=Tri@2804;data source=VCCDBVCC.mssql.somee.com;persist security info=False;initial catalog=VCCDBVCC;TrustServerCertificate=True"

$rootDir  = "D:\VCC.Solution.v2"
$stageDir = "$rootDir\_publish_somee\stage"
$zipPath  = "$rootDir\_publish_somee\VCC_Deploy.zip"

Write-Host "=== 1. CAP NHAT CHUOI KET NOI SQL SERVER ===" -ForegroundColor Cyan
foreach ($file in @("$rootDir\src\VCC.Web\appsettings.json", "$rootDir\src\VCC.Api\appsettings.json")) {
    if (Test-Path $file) {
        $json = Get-Content -Path $file -Raw -Encoding UTF8 | ConvertFrom-Json
        if (-not $json.ConnectionStrings) {
            $json | Add-Member -MemberType NoteProperty -Name "ConnectionStrings" -Value ([PSCustomObject]@{})
        }
        $json.ConnectionStrings | Add-Member -MemberType NoteProperty -Name "DefaultConnection" -Value $connStr -Force
        $json | ConvertTo-Json -Depth 10 | Set-Content -Path $file -Encoding UTF8
        Write-Host "-> Da cap nhat: $file" -ForegroundColor Green
    }
}

Write-Host "=== 2. PUBLISH RELEASE & NEN ZIP ===" -ForegroundColor Cyan
if (Test-Path "$rootDir\_publish_somee") { Remove-Item "$rootDir\_publish_somee" -Recurse -Force }
New-Item -ItemType Directory -Path $stageDir -Force | Out-Null

dotnet publish "$rootDir\src\VCC.Web\VCC.Web.csproj" -c Release -o $stageDir
dotnet publish "$rootDir\src\VCC.Api\VCC.Api.csproj" -c Release -o "$stageDir\api"
Get-ChildItem -Path $stageDir -Filter "appsettings.Development.json" -Recurse | Remove-Item -Force -ErrorAction SilentlyContinue

Compress-Archive -Path "$stageDir\*" -DestinationPath $zipPath -Force
Write-Host "-> Da nen xong file: $zipPath" -ForegroundColor Green

Write-Host "=== 3. UPLOAD LEN SOMEE QUA FTP ===" -ForegroundColor Cyan
try {
    $ftpRequest = [System.Net.FtpWebRequest]::Create($ftpUrl)
    $ftpRequest.Credentials = New-Object System.Net.NetworkCredential($ftpUser, $ftpPass)
    $ftpRequest.Method = [System.Net.WebRequestMethods+Ftp]::UploadFile
    $ftpRequest.UseBinary = $true
    $ftpRequest.UsePassive = $true

    $fileBytes = [System.IO.File]::ReadAllBytes($zipPath)
    $ftpRequest.ContentLength = $fileBytes.Length

    $reqStream = $ftpRequest.GetRequestStream()
    $reqStream.Write($fileBytes, 0, $fileBytes.Length)
    $reqStream.Close()

    $res = $ftpRequest.GetResponse()
    Write-Host "[THANH CONG] Da upload len Somee! ($($res.StatusDescription.Trim()))" -ForegroundColor Green
    $res.Close()
}
catch {
    Write-Host "[THONG BAO FTP] $_" -ForegroundColor Yellow
    Write-Host "-> Ban hay mo File Manager tren Somee va Upload truc tiep file: $zipPath" -ForegroundColor White
}

