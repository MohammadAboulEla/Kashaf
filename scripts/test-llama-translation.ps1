param(
    [string]$LlamaExe = "C:\src\llama\b12387\bin\llama-server.exe",
    [string]$ModelsRoot = "E:\GGUFs",
    [string]$ModelFilter = "",
    [string]$TargetLanguage = "Arabic",
    [int]$Port = 18080,
    [int]$GpuLayers = 99,
    [int]$CtxSize = 4096,
    [string]$ExtraArgs = ""
)

$ErrorActionPreference = "Stop"
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8

if (-not (Test-Path $LlamaExe)) {
    Write-Error "llama-server.exe not found at: $LlamaExe"
    exit 1
}

if (-not (Test-Path $ModelsRoot)) {
    Write-Error "Models directory not found at: $ModelsRoot"
    exit 1
}

$models = Get-ChildItem -Path $ModelsRoot -Filter "*.gguf" -Recurse -File |
    Where-Object { $_.Name -notlike "*mmproj*" } |
    Where-Object { [string]::IsNullOrWhiteSpace($ModelFilter) -or $_.FullName -like "*$ModelFilter*" } |
    Sort-Object FullName

if (-not $models -or $models.Count -eq 0) {
    Write-Error "No matching .gguf models found in $ModelsRoot (filter: '$ModelFilter')."
    exit 1
}

$testCases = @(
    @{
        Name = "SingleWord"
        Text = "Adventure"
    },
    @{
        Name = "Dialogue"
        Text = "Hi, Makadi! I was just thinkin' something over, and the moment I saw you, it all suddenly clicked."
    },
    @{
        Name = "MultiLineList"
        Text = "1. Ownership of the purchased house;`n2. Interior finishings to brighten up the living"
    },
    @{
        Name = "TaggedWords"
        Text = 'My first <span id="k0">Cape Honey Bee</span>, which has extremely high <span id="k1">toxicity</span>.'
    }
)

function Wait-LlamaHealth {
    param(
        [int]$ServerPort,
        [System.Diagnostics.Process]$Process,
        [int]$TimeoutSeconds = 60
    )

    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    $url = "http://127.0.0.1:$ServerPort/health"

    while ((Get-Date) -lt $deadline) {
        if ($Process.HasExited) {
            return $false
        }
        try {
            $resp = Invoke-WebRequest -Uri $url -Method Get -TimeoutSec 2 -UseBasicParsing
            if ($resp.StatusCode -eq 200) {
                return $true
            }
        } catch {
            # Server still loading model
        }
        Start-Sleep -Milliseconds 500
    }
    return $false
}

function Invoke-LlamaTranslation {
    param(
        [int]$ServerPort,
        [string]$Text,
        [string]$TargetLang
    )

    $systemPrompt = "You are a professional translator. Translate the user's text into natural, concise $TargetLang. Output only the translation with no explanation."
    if ($Text.Contains('<span id="k')) {
        $systemPrompt += ' Preserve any <span id="k...">...</span> tags around the corresponding translated words.'
    }

    $payload = @{
        messages = @(
            @{ role = "system"; content = $systemPrompt },
            @{ role = "user"; content = $Text }
        )
        temperature = 0.2
        max_tokens = 512
        stream = $false
    } | ConvertTo-Json -Depth 5 -Compress

    $bytes = [System.Text.Encoding]::UTF8.GetBytes($payload)
    $url = "http://127.0.0.1:$ServerPort/v1/chat/completions"

    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    $response = Invoke-RestMethod -Uri $url -Method Post -ContentType "application/json; charset=utf-8" -Body $bytes -TimeoutSec 120
    $sw.Stop()

    $raw = [string]$response.choices[0].message.content
    $cleaned = [regex]::Replace($raw, '(?s)<think>.*?</think>', '').Trim()

    return [PSCustomObject]@{
        LatencyMs = $sw.ElapsedMilliseconds
        Output = $cleaned
    }
}

$outLog = Join-Path $env:TEMP "llama-test-$Port.out.log"
$errLog = Join-Path $env:TEMP "llama-test-$Port.err.log"

foreach ($model in $models) {
    $sizeMb = [math]::Round($model.Length / 1MB, 1)
    Write-Host "============================================================" -ForegroundColor Cyan
    Write-Host "Model: $($model.Name) ($sizeMb MB)" -ForegroundColor Cyan
    Write-Host "Path:  $($model.FullName)" -ForegroundColor DarkGray

    $argList = @(
        "-m", "`"$($model.FullName)`"",
        "--host", "127.0.0.1",
        "--port", $Port.ToString(),
        "-ngl", $GpuLayers.ToString(),
        "-c", $CtxSize.ToString()
    )

    if (-not [string]::IsNullOrWhiteSpace($ExtraArgs)) {
        $argList += $ExtraArgs
    }

    $proc = $null
    try {
        $proc = Start-Process -FilePath $LlamaExe -ArgumentList $argList -PassThru -NoNewWindow -RedirectStandardOutput $outLog -RedirectStandardError $errLog
        $ready = Wait-LlamaHealth -ServerPort $Port -Process $proc -TimeoutSeconds 60
        if (-not $ready) {
            Write-Host "Server failed to become healthy within 60s." -ForegroundColor Red
            if (Test-Path $errLog) {
                Get-Content $errLog -Tail 20 | Write-Host -ForegroundColor DarkRed
            }
            continue
        }

        foreach ($tc in $testCases) {
            try {
                $res = Invoke-LlamaTranslation -ServerPort $Port -Text $tc.Text -TargetLang $TargetLanguage
                $notes = @()

                if ($tc.Text.Contains("`n")) {
                    $hasNewline = $res.Output.Contains("`n")
                    $notes += "newlines=$hasNewline"
                }
                if ($tc.Text.Contains('<span id="k')) {
                    $hasK0 = $res.Output.Contains('<span id="k0">')
                    $hasK1 = $res.Output.Contains('<span id="k1">')
                    $notes += "spans=($hasK0,$hasK1)"
                }

                $noteStr = if ($notes.Count -gt 0) { " | " + ($notes -join ", ") } else { "" }
                Write-Host "[$($tc.Name)] ($($res.LatencyMs) ms$noteStr)" -ForegroundColor Green
                Write-Host "  IN:  $($tc.Text -replace "`n", '\n')" -ForegroundColor DarkGray
                Write-Host "  OUT: $($res.Output -replace "`n", '\n')"
            } catch {
                Write-Host "[$($tc.Name)] ERROR: $($_.Exception.Message)" -ForegroundColor Red
            }
        }
    } finally {
        if ($proc -and -not $proc.HasExited) {
            Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue
            $proc.WaitForExit(5000) | Out-Null
        }
    }
}
