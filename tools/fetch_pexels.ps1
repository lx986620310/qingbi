# 轻壁 v1.8 - 从 Pexels 下载 100 张分类壁纸并生成离线索引
# 用法：pwsh -File fetch_pexels.ps1 [-OutDir "Pexels壁纸"]
param(
    [string]$OutDir = (Join-Path (Split-Path -Parent $PSScriptRoot) 'Pexels壁纸')
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
Add-Type -AssemblyName System.Drawing

$apiHeaders = @{
    'User-Agent' = 'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36'
    'Accept' = 'application/json'
    'Secret-Key' = 'H2jk9uKnhRmL6WPwh89zBezWvr'
    'Referer' = 'https://www.pexels.com/'
}
$imgHeaders = @{ 'User-Agent' = 'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/131.0 Safari/537.36'; 'Referer' = 'https://www.pexels.com/' }

# 11 个实体分类合计 100 张（推荐分类自动从这些图片中聚合，不重复计数）
$plan = @(
    @{ key = 'landscape';    count = 12; query = 'mountain lake landscape'; width = 1920 },
    @{ key = 'nature';       count = 10; query = 'nature waterfall forest'; width = 1920 },
    @{ key = 'animal';       count = 8;  query = 'wild animals';            width = 1920 },
    @{ key = 'beauty';       count = 10; query = 'woman portrait outdoors'; width = 1920 },
    @{ key = 'car';          count = 8;  query = 'sports car';              width = 1920 },
    @{ key = 'fresh';        count = 8;  query = 'spring flowers';          width = 1920 },
    @{ key = 'abstract';     count = 8;  query = 'abstract colorful';       width = 1920 },
    @{ key = 'space';        count = 8;  query = 'starry night sky';        width = 1920 },
    @{ key = 'architecture'; count = 8;  query = 'modern architecture';     width = 1920 },
    @{ key = 'minimal';      count = 8;  query = 'minimalist';              width = 1920 },
    @{ key = '4k';           count = 12; query = '4k nature';               width = 2560 }
)

$today = Get-Date -Format 'yyyyMMdd'
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$used = New-Object 'System.Collections.Generic.HashSet[string]'
$items = New-Object 'System.Collections.Generic.List[object]'

function Get-Candidates([string]$query, [int]$page) {
    $url = 'https://www.pexels.com/en-us/api/v3/search/photos?query=' + [uri]::EscapeDataString($query) +
        '&page=' + $page + '&per_page=24&orientation=landscape&locale=en-US'
    $j = Invoke-RestMethod -Uri $url -Headers $apiHeaders -TimeoutSec 30
    return @($j.data)
}

foreach ($p in $plan) {
    $key = $p.key
    $need = [int]$p.count
    $got = 0
    $page = 1
    Write-Host "[$key] 需要 $need 张..."
    while ($got -lt $need -and $page -le 4) {
        $list = Get-Candidates $p.query $page
        foreach ($row in $list) {
            if ($got -ge $need) { break }
            $a = $row.attributes
            if ($null -eq $a) { continue }
            $id = [string]$a.id
            if ([string]::IsNullOrEmpty($id)) { $id = [string]$row.id }
            if ([string]::IsNullOrEmpty($id) -or $used.Contains($id)) { continue }
            if ([int]$a.width -lt [int]$a.height -or [int]$a.width -lt 1280) { continue }
            $large = [string]$a.image.large
            if ([string]::IsNullOrEmpty($large)) { continue }

            $dl = [regex]::Replace($large, '([?&])w=\d+', ('$1w=' + $p.width))
            if ($dl -notmatch '[?&]w=\d+') { $dl += '&w=' + $p.width }
            $file = "pexels_$id.jpg"
            $dest = Join-Path $OutDir $file
            $needDownload = $true
            if (Test-Path -LiteralPath $dest) {
                try {
                    $chk = [System.Drawing.Image]::FromFile($dest)
                    if ($chk.Width -ge 1000) { $needDownload = $false }
                    $chk.Dispose()
                } catch { $needDownload = $true }
            }
            if ($needDownload) {
                $tmp = $dest + '.part'
                try {
                    Invoke-WebRequest -Uri $dl -Headers $imgHeaders -OutFile $tmp -TimeoutSec 60
                    $chk = [System.Drawing.Image]::FromFile($tmp)
                    $iw = $chk.Width; $ih = $chk.Height
                    $chk.Dispose()
                    if ($iw -lt 1000) { throw "图片尺寸异常 ${iw}x${ih}" }
                    Move-Item -LiteralPath $tmp -Destination $dest -Force
                } catch {
                    Write-Warning "跳过 $id：$($_.Exception.Message)"
                    if (Test-Path -LiteralPath $tmp) { Remove-Item -LiteralPath $tmp -Force -ErrorAction SilentlyContinue }
                    continue
                }
            }

            $author = (($a.user.first_name + ' ' + $a.user.last_name).Trim())
            if ([string]::IsNullOrEmpty($author)) { $author = 'Pexels 摄影师' }
            $title = [string]$a.alt
            if ([string]::IsNullOrEmpty($title)) { $title = [string]$a.title }
            if ([string]::IsNullOrEmpty($title)) { $title = 'Pexels 精选壁纸' }
            $title = ($title -replace '\s+', ' ').Trim()
            if ($title.Length -gt 24) { $title = $title.Substring(0, 24).Trim() + '…' }

            $used.Add($id) | Out-Null
            $items.Add([ordered]@{
                Id = $id
                Source = 'pexels'
                Category = $key
                Title = $title
                Copyright = ('Pexels License · 摄影：' + $author)
                Date = $today
                PreviewUrl = ('https://www.pexels.com/photo/' + $id + '/')
                UhdUrl = $dl
                PreviewFile = $file
                UhdFile = $file
                Width = $iw
                Height = $ih
                Author = $author
            })
            $got++
        }
        $page++
    }
    Write-Host "[$key] 完成 $got/$need"
    if ($got -lt $need) { throw "分类 $key 只获取到 $got/$need 张" }
}

$manifest = [ordered]@{
    version = 1
    date = $today
    license = 'Pexels License'
    source = 'https://www.pexels.com'
    count = $items.Count
    items = $items
}
$jsonPath = Join-Path $OutDir 'index.json'
$json = $manifest | ConvertTo-Json -Depth 6
[System.IO.File]::WriteAllText($jsonPath, $json, (New-Object System.Text.UTF8Encoding($false)))
Write-Host "完成：$($items.Count) 张，写入 $jsonPath"