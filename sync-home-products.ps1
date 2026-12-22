# 1. Tìm file Products.razor, trang chủ (Home.razor / Index.razor) và CSS đi kèm
$productsFile = Get-ChildItem -Path . -Recurse -Filter "Products.razor" | Select-Object -First 1
$indexFile = Get-ChildItem -Path . -Recurse -Include "Home.razor", "Index.razor" | Select-Object -First 1
$productsCss = Get-ChildItem -Path . -Recurse -Filter "Products.razor.css" | Select-Object -First 1
$globalCss = Get-ChildItem -Path . -Recurse -Filter "vcc.css" | Select-Object -First 1

if (-not $productsFile -or -not $indexFile) {
    Write-Host "Lỗi: Không tìm thấy Products.razor hoặc Home.razor/Index.razor!" -ForegroundColor Red
    exit
}

# 2. Tạo bản sao lưu .bak trước khi sửa
Copy-Item $indexFile.FullName "$($indexFile.FullName).bak" -Force

# 3. Đọc nội dung file Products và Index
$productsContent = Get-Content $productsFile.FullName -Raw -Encoding UTF8
$indexContent = Get-Content $indexFile.FullName -Raw -Encoding UTF8

# 4. Lấy tên biến danh sách sản phẩm trong trang Index (ví dụ: products, featuredProducts...)
$indexListVar = "products"
if ($indexContent -match '@foreach\s*\(\s*(?:var|[\w<>]+)\s+\w+\s+in\s+([\w\.]+)\s*\)') {
    $indexListVar = $matches[1]
}

# 5. Trích xuất khối lưới sản phẩm từ Products.razor
if ($productsContent -match '(?s)(<div[^>]*class="[^"]*(?:product|grid|row)[^"]*"[^>]*>\s*@foreach\s*\([^\)]+\)\s*\{.*?\}\s*</div>)') {
    $productGridBlock = $matches[1]
    # Đồng bộ tên biến danh sách sản phẩm cho khớp với trang Index
    $productGridBlock = $productGridBlock -replace '(@foreach\s*\(\s*(?:var|[\w<>]+)\s+\w+\s+in\s+)[\w\.]+', "`${1}$indexListVar"

    if ($indexContent -match '(?s)<div[^>]*class="[^"]*(?:product|grid|row)[^"]*"[^>]*>\s*@foreach\s*\([^\)]+\)\s*\{.*?\}\s*</div>') {
        $newIndexContent = $indexContent -replace '(?s)<div[^>]*class="[^"]*(?:product|grid|row)[^"]*"[^>]*>\s*@foreach\s*\([^\)]+\)\s*\{.*?\}\s*</div>', $productGridBlock
        Set-Content -Path $indexFile.FullName -Value $newIndexContent -Encoding UTF8
        Write-Host "Đã cập nhật HTML thẻ sản phẩm trong $($indexFile.Name)!" -ForegroundColor Green
    } else {
        Write-Host "Không tìm thấy khối div bao ngoài @foreach ở $($indexFile.Name)." -ForegroundColor Yellow
        exit
    }
} else {
    Write-Host "Không trích xuất được khối sản phẩm từ $($productsFile.Name)." -ForegroundColor Yellow
    exit
}

# 6. Đồng bộ CSS nếu Products.razor có file CSS cô lập (Products.razor.css)
if ($productsCss) {
    $indexCssPath = "$($indexFile.FullName).css"
    Copy-Item $productsCss.FullName $indexCssPath -Force
    Write-Host "Đã tạo/cập nhật file CSS đồng bộ: $indexCssPath" -ForegroundColor Green
}

# 7. Đẩy code lên nhánh TonyTan1997
$targetBranch = "TonyTan1997"
git checkout -B $targetBranch
git add .
git commit -m "Sync product card UI on Home/Index with Products page"
git push -u origin $targetBranch

Write-Host "Hoàn tất! Đã lưu script tại sync-home-products.ps1 và đẩy code lên nhánh $targetBranch." -ForegroundColor Cyan
