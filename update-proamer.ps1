# تحديث Proamer بضغطة واحدة
# يقرأ آخر Release من مستودع GitHub الخاص، ينزّل ملف proamer.exe، ويستبدل النسخة القديمة.
# من غير git، ومن غير .NET SDK، ومن غير أي أوامر يكتبها المستخدم.

$ErrorActionPreference = 'Stop'

# ---- إعدادات المستودع (بتتغيّر من غير كود) ----
$RepoOwner = 'botamer550'
$RepoName  = 'proamer'
$AssetPattern = 'proamer-*.exe'

# ---- مسارات محلية ----
$AppDir    = Split-Path -Parent $MyInvocation.MyCommand.Path
$ExePath   = Join-Path $AppDir 'proamer.exe'
$StateDir  = Join-Path $env:LOCALAPPDATA 'Proamer'
$TokenFile = Join-Path $StateDir 'github-token.dat'
$VerFile   = Join-Path $StateDir 'installed-version.txt'

function Say($msg) { Write-Host $msg }
function Fail($msg) {
    Write-Host ''
    Write-Host '==============================' -ForegroundColor Red
    Write-Host ' التحديث وقف' -ForegroundColor Red
    Write-Host $msg -ForegroundColor Red
    Write-Host '==============================' -ForegroundColor Red
    Write-Host ''
    Read-Host 'دوس Enter عشان تقفل'
    exit 1
}

try {
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    if (-not (Test-Path $StateDir)) { New-Item -ItemType Directory -Path $StateDir -Force | Out-Null }

    # ---- 1) التوكن: مقروء من ملف مشفّر على الجهاز، ومش موجود في المستودع ----
    $token = ''
    if (Test-Path $TokenFile) {
        try {
            $enc = [IO.File]::ReadAllBytes($TokenFile)
            $token = [Text.Encoding]::UTF8.GetString(
                [Security.Cryptography.ProtectedData]::Unprotect($enc, $null, [Security.Cryptography.DataProtectionScope]::CurrentUser))
        } catch { $token = '' }
    }

    if ([string]::IsNullOrWhiteSpace($token)) {
        Say ''
        Say ' محتاج مرة واحدة بس: GitHub token بصلاحية قراءة المستودع.'
        Say ' (الصفحة: GitHub > Settings > Developer settings > Fine-grained tokens)'
        Say ''
        $sec = Read-Host ' الصق التوكن هنا (مش هيظهر على الشاشة)' -AsSecureString
        $bstr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($sec)
        try { $token = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($bstr) }
        finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr) }
        if ([string]::IsNullOrWhiteSpace($token)) { Fail 'مفيش توكن. التحديث محتاج توكن قراءة للمستودع الخاص.' }
        $enc = [Security.Cryptography.ProtectedData]::Protect(
            [Text.Encoding]::UTF8.GetBytes($token.Trim()), $null, [Security.Cryptography.DataProtectionScope]::CurrentUser)
        [IO.File]::WriteAllBytes($TokenFile, $enc)
        Say ' اتخزن مشفّر على جهازك.'
    }

    $headers = @{
        'Authorization'        = "Bearer $($token.Trim())"
        'Accept'               = 'application/vnd.github+json'
        'User-Agent'           = 'Proamer-Updater'
        'X-GitHub-Api-Version' = '2022-11-28'
    }

    # ---- 2) آخر إصدار ----
    Say ' بجيب آخر إصدار...'
    $api = "https://api.github.com/repos/$RepoOwner/$RepoName/releases/latest"
    try {
        $rel = Invoke-RestMethod -Uri $api -Headers $headers -Method Get
    } catch {
        if ($_.Exception.Response -and $_.Exception.Response.StatusCode.value__ -eq 401) {
            Remove-Item $TokenFile -Force -ErrorAction SilentlyContinue
            Fail 'التوكن مرفوض. شغّل التحديث تاني وهنطلب توكن جديد.'
        }
        if ($_.Exception.Response -and $_.Exception.Response.StatusCode.value__ -eq 404) {
            Fail 'مفيش إصدار منشور لسه، أو المستودع مش موجود. اتأكد من اسم المستودع.'
        }
        Fail "مش قادر أوصل لـ GitHub: $($_.Exception.Message)"
    }

    $asset = $rel.assets | Where-Object { $_.name -like $AssetPattern } | Select-Object -First 1
    if (-not $asset) { Fail "آخر إصدار ($($rel.tag_name)) مفيهوش ملف exe." }

    $installed = ''
    if (Test-Path $VerFile) { $installed = (Get-Content $VerFile -Raw).Trim() }
    if ($installed -eq $rel.tag_name -and (Test-Path $ExePath)) {
        Say " عندك آخر نسخة بالفعل ($($rel.tag_name))."
        Say ' بفتح البرنامج...'
        Start-Process -FilePath $ExePath
        exit 0
    }

    # ---- 3) التنزيل لمكان مؤقت ----
    $tmp = Join-Path $env:TEMP ("proamer-" + [guid]::NewGuid().ToString('N') + '.exe')
    $dlHeaders = @{
        'Authorization' = "Bearer $($token.Trim())"
        'Accept'        = 'application/octet-stream'
        'User-Agent'    = 'Proamer-Updater'
    }
    $sizeMb = [math]::Round($asset.size / 1MB, 1)
    Say " بنزّل $($asset.name) ($sizeMb ميجا)..."
    try {
        Invoke-WebRequest -Uri "https://api.github.com/repos/$RepoOwner/$RepoName/releases/assets/$($asset.id)" `
            -Headers $dlHeaders -OutFile $tmp -UseBasicParsing
    } catch {
        if (Test-Path $tmp) { Remove-Item $tmp -Force -ErrorAction SilentlyContinue }
        Fail "التنزيل فشل: $($_.Exception.Message)"
    }

    # ---- 4) التحقق قبل أي استبدال ----
    if (-not (Test-Path $tmp)) { Fail 'الملف ما نزلش.' }
    $got = (Get-Item $tmp).Length
    if ($asset.size -gt 0 -and $got -ne $asset.size) {
        Remove-Item $tmp -Force -ErrorAction SilentlyContinue
        Fail "الملف ناقص: نزل $got بايت والمتوقع $($asset.size). النسخة القديمة زي ما هي."
    }
    if ($asset.digest -and $asset.digest.StartsWith('sha256:')) {
        $want = $asset.digest.Substring(7).ToLower()
        $have = (Get-FileHash -Path $tmp -Algorithm SHA256).Hash.ToLower()
        if ($want -ne $have) {
            Remove-Item $tmp -Force -ErrorAction SilentlyContinue
            Fail 'الملف اللي نزل مش مطابق للبصمة. اتوقف والنسخة القديمة زي ما هي.'
        }
        Say ' البصمة اتأكدت.'
    }

    # ---- 5) استبدال آمن: لو البرنامج شغال بنقوله، ولو فشل أي خطوة بنرجّع القديم ----
    $running = Get-Process -Name 'proamer' -ErrorAction SilentlyContinue
    if ($running) {
        Remove-Item $tmp -Force -ErrorAction SilentlyContinue
        Fail 'البرنامج شغال دلوقتي. اقفله من أيقونة شريط المهام (كليك يمين > خروج) وشغّل التحديث تاني.'
    }

    $backup = Join-Path $AppDir 'proamer.previous.exe'
    $staged = Join-Path $AppDir 'proamer.new.exe'
    Copy-Item $tmp $staged -Force
    Remove-Item $tmp -Force -ErrorAction SilentlyContinue

    if (Test-Path $ExePath) {
        if (Test-Path $backup) { Remove-Item $backup -Force -ErrorAction SilentlyContinue }
        try {
            Move-Item -Path $ExePath -Destination $backup -Force
        } catch {
            Remove-Item $staged -Force -ErrorAction SilentlyContinue
            Fail 'مش قادر أستبدل الملف. اقفل البرنامج وجرّب تاني.'
        }
    }

    try {
        Move-Item -Path $staged -Destination $ExePath -Force
    } catch {
        if (Test-Path $backup) { Move-Item -Path $backup -Destination $ExePath -Force -ErrorAction SilentlyContinue }
        Remove-Item $staged -Force -ErrorAction SilentlyContinue
        Fail 'الاستبدال فشل، ورجّعت النسخة القديمة زي ما كانت.'
    }

    Set-Content -Path $VerFile -Value $rel.tag_name -Encoding UTF8
    Say " اتحدّث لـ $($rel.tag_name)."
    if (Test-Path $backup) { Remove-Item $backup -Force -ErrorAction SilentlyContinue }
    Say ' بفتح البرنامج...'
    Start-Process -FilePath $ExePath
    exit 0
}
catch {
    Fail "خطأ غير متوقع: $($_.Exception.Message)"
}
