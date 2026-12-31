<#
.SYNOPSIS
	Publishes ASCII Hero as the Release (AOT) build and serves it locally, so frame rate can be judged
	at the speed players get on GitHub Pages. F5 / Ctrl+F5 in Visual Studio run interpreted IL and are
	roughly ten times slower.

.DESCRIPTION
	Runs the same publish as .github/workflows/deploy-gh-pages.yml, writes the same asset manifest,
	then serves the result under /ASCII-Hero/ (the standalone build's base href) and opens it in an
	Edge app window. Press Ctrl+C in this window to stop the server.

.PARAMETER Port
	Local port to serve on. Default 8090.

.PARAMETER SkipPublish
	Reuse the previous publish output instead of publishing again (only useful if nothing changed).

.PARAMETER NoBrowser
	Do not open a browser window.

.EXAMPLE
	.\tools\Run-ReleaseLocal.ps1
#>
param(
	[int]$Port = 8090,
	[switch]$SkipPublish,
	[switch]$NoBrowser
)

$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
$project = Join-Path $repoRoot 'ASCII Hero\ASCII Hero.Client\ASCII Hero.Client.csproj'
$publishDir = Join-Path $env:TEMP 'asciihero-release'
$webRoot = Join-Path $publishDir 'wwwroot'
$basePath = '/ASCII-Hero/'

if (-not $SkipPublish) {
	if (Test-Path $publishDir) {
		Remove-Item $publishDir -Recurse -Force
	}

	Write-Host 'Publishing Release (AOT) build - this takes a few minutes...' -ForegroundColor Cyan
	& dotnet publish $project -c Release -o $publishDir -p:StandaloneBuild=true
	if ($LASTEXITCODE -ne 0) {
		throw "dotnet publish failed (exit code $LASTEXITCODE). If it mentions a missing workload, run: dotnet workload restore `"$project`""
	}

	# Same manifest the GitHub Pages workflow writes: lists every asset so the game never requests optional files a world lacks.
	$root = (Resolve-Path $webRoot).Path
	$paths = Get-ChildItem "$root\Assets" -Recurse -File |
		ForEach-Object { $_.FullName.Substring($root.Length + 1).Replace('\', '/') } |
		Sort-Object
	[IO.File]::WriteAllLines("$root\Assets\manifest.txt", $paths)
}
elseif (-not (Test-Path $webRoot)) {
	throw "No previous publish found at $publishDir. Run again without -SkipPublish."
}

$webRoot = (Resolve-Path $webRoot).Path
$mimeTypes = @{
	'.html' = 'text/html'; '.js' = 'text/javascript'; '.mjs' = 'text/javascript'; '.css' = 'text/css'
	'.json' = 'application/json'; '.wasm' = 'application/wasm'; '.txt' = 'text/plain; charset=utf-8'
	'.ini' = 'text/plain; charset=utf-8'; '.htm' = 'text/html'; '.svg' = 'image/svg+xml'
	'.png' = 'image/png'; '.ico' = 'image/x-icon'; '.woff' = 'font/woff'; '.woff2' = 'font/woff2'
	'.wav' = 'audio/wav'; '.mp3' = 'audio/mpeg'; '.ogg' = 'audio/ogg'
}

$listener = [System.Net.HttpListener]::new()
$listener.Prefixes.Add("http://127.0.0.1:$Port/")
$listener.Start()
$url = "http://127.0.0.1:$Port$basePath"
Write-Host "Serving $webRoot" -ForegroundColor Cyan
Write-Host "Open $url  (Ctrl+C here to stop)" -ForegroundColor Green

if (-not $NoBrowser) {
	# Match the development launcher's window size for the 80x25, 16x32-pixel canvas.
	# A separate profile keeps Edge from handing this launch to an existing process and ignoring the size.
	$edgeProfile = Join-Path $env:TEMP 'AsciiHeroReleaseEdgeAppMode'
	try { Start-Process 'msedge.exe' -ArgumentList "--app=$url", '--window-size=1312,864', "--user-data-dir=`"$edgeProfile`"" }
	catch { Start-Process $url }
}

try {
	while ($listener.IsListening) {
		# Polling instead of a blocking GetContext() so Ctrl+C is honoured.
		$pending = $listener.GetContextAsync()
		while (-not $pending.AsyncWaitHandle.WaitOne(200)) { }
		$context = $pending.Result
		$response = $context.Response
		try {
			$requestPath = [Uri]::UnescapeDataString($context.Request.Url.AbsolutePath)
			if (-not $requestPath.StartsWith($basePath, [StringComparison]::OrdinalIgnoreCase)) {
				$response.StatusCode = 302
				$response.RedirectLocation = $basePath
				continue
			}

			$relative = $requestPath.Substring($basePath.Length).Replace('/', '\')
			$file = [IO.Path]::GetFullPath((Join-Path $webRoot $relative))
			if (-not $file.StartsWith($webRoot, [StringComparison]::OrdinalIgnoreCase)) {
				$response.StatusCode = 403
				continue
			}
			if (Test-Path $file -PathType Container) {
				$file = Join-Path $file 'index.html'
			}
			# Extensionless paths fall back to the app shell; missing files with an extension are real 404s.
			if (-not (Test-Path $file -PathType Leaf) -and -not [IO.Path]::HasExtension($file)) {
				$file = Join-Path $webRoot 'index.html'
			}
			if (-not (Test-Path $file -PathType Leaf)) {
				$response.StatusCode = 404
				continue
			}

			$bytes = [IO.File]::ReadAllBytes($file)
			$contentType = $mimeTypes[[IO.Path]::GetExtension($file).ToLowerInvariant()]
			$response.ContentType = if ($contentType) { $contentType } else { 'application/octet-stream' }
			$response.Headers.Add('Cache-Control', 'no-store')
			$response.ContentLength64 = $bytes.Length
			$response.OutputStream.Write($bytes, 0, $bytes.Length)
		}
		catch {
			# A browser that cancels a request mid-response is normal; keep serving.
		}
		finally {
			$response.Close()
		}
	}
}
finally {
	$listener.Stop()
	$listener.Close()
}
