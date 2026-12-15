# Package Test Site Setup Script
# Creates a fresh Umbraco site with all Umbraco.AI packages from nightly/prerelease/release feeds

param(
    [string]$SiteName = "Umbraco.AI.PackageTestSite",
    [ValidateSet("nightly", "prereleases", "release")]
    [string]$Feed = "nightly",
    [switch]$SkipTemplateInstall,
    [switch]$Force
)

$ErrorActionPreference = "Stop"

# Feed URLs
$FeedUrls = @{
    "nightly" = "https://www.myget.org/F/umbraconightly/api/v3/index.json"
    "prereleases" = "https://www.myget.org/F/umbracoprereleases/api/v3/index.json"
    "release" = "https://api.nuget.org/v3/index.json"
}

$FeedUrl = $FeedUrls[$Feed]

# Determine repository root (parent of scripts folder)
$ScriptDir = $PSScriptRoot
$RepoRoot = (Resolve-Path (Split-Path -Parent $ScriptDir)).Path

# Change to repository root to ensure consistent behavior
Push-Location $RepoRoot

# Detect major version from the Umbraco.Cms.Core lower bound in Directory.Packages.props
$packagesPropsPath = Join-Path $RepoRoot "Directory.Packages.props"
if (-not (Test-Path $packagesPropsPath)) {
    Write-Host "ERROR: Could not find $packagesPropsPath" -ForegroundColor Red
    exit 1
}
$packagesContent = Get-Content $packagesPropsPath -Raw
if (-not ($packagesContent -match 'Include="Umbraco\.Cms\.Core" Version="\[([^,]+),')) {
    Write-Host "ERROR: Could not find Umbraco.Cms.Core version range in $packagesPropsPath" -ForegroundColor Red
    exit 1
}
$VersionMajor = [int]($matches[1] -split '\.')[0]

Write-Host "=== Umbraco.AI Feed Test Site Setup ===" -ForegroundColor Cyan
Write-Host "Working directory: $RepoRoot" -ForegroundColor Gray
Write-Host "Feed: $Feed ($FeedUrl)" -ForegroundColor Gray
Write-Host "Site name: $SiteName" -ForegroundColor Gray
Write-Host "Version: v$VersionMajor (from Directory.Packages.props)" -ForegroundColor Gray
Write-Host ""

# Check if specific site folder already exists
$sitePath = "demos\v$VersionMajor\$SiteName"
if ((Test-Path $sitePath) -and -not $Force) {
    Write-Host "Site folder '$sitePath' already exists. Use -Force to recreate." -ForegroundColor Yellow
    exit 0
}

# Clean up existing site if Force
if ($Force -and (Test-Path $sitePath)) {
    Write-Host "Removing existing site folder '$sitePath'..." -ForegroundColor Yellow
    Remove-Item -Recurse -Force $sitePath
}

# Nothing below touches machine-wide state, so several sites (on different version lines)
# can be set up at once: templates go in a folder per version line, and each site restores
# into its own package folder (see nuget.config below), so no shared cache is cleared.

# Step 1: Install Umbraco templates into this version line's own template folder
$TemplateVersion = $matches[1]  # Umbraco.Cms.Core lower bound already captured above
$TemplateHive = Join-Path $RepoRoot "demos\v$VersionMajor\.templates"
if (-not $SkipTemplateInstall -or -not (Test-Path $TemplateHive)) {
    $IsTemplatePrerelease = $TemplateVersion -match '-'

    Write-Host "Installing Umbraco templates ($TemplateVersion) into $TemplateHive..." -ForegroundColor Green
    if ($IsTemplatePrerelease) {
        Write-Host "NOTE: Prerelease template ($TemplateVersion) requires the umbracoprereleases MyGet source." -ForegroundColor Yellow
    }
    dotnet new install "Umbraco.Templates::$TemplateVersion" --force --debug:custom-hive $TemplateHive
}

# Step 2: Create demo folder
Write-Host "Creating demo folder 'demos\v$VersionMajor'..." -ForegroundColor Green
New-Item -ItemType Directory -Path "demos\v$VersionMajor" -Force | Out-Null

# Step 3: Create the Umbraco site
Write-Host "Creating Umbraco site '$SiteName'..." -ForegroundColor Green
Push-Location "demos\v$VersionMajor"
dotnet new umbraco --force -n $SiteName --friendly-name "Administrator" --email "admin@example.com" --password "password1234" --development-database-type SQLite --debug:custom-hive $TemplateHive
Pop-Location

# Step 4: Configure NuGet sources and PackageSourceMapping
Write-Host "Configuring NuGet sources and package routing..." -ForegroundColor Green
Push-Location "demos\v$VersionMajor\$SiteName"

# Determine feed name
$feedName = switch ($Feed) {
    "nightly" { "UmbracoNightly" }
    "prereleases" { "UmbracoPreReleases" }
    "release" { "NuGet.org" }
}

# Create complete nuget.config with sources and PackageSourceMapping
$nugetConfig = "nuget.config"

# For release feed, use simpler config (NuGet.org only)
if ($Feed -eq "release") {
    Write-Host "Creating nuget.config for NuGet.org..." -ForegroundColor Gray
    $configContent = @"
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <config>
    <add key="globalPackagesFolder" value=".nuget/packages" />
  </config>
  <packageSources>
    <clear />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
</configuration>
"@
} else {
    Write-Host "Creating nuget.config with package source mapping..." -ForegroundColor Gray
    $configContent = @"
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <config>
    <add key="globalPackagesFolder" value=".nuget/packages" />
  </config>
  <packageSources>
    <clear />
    <add key="$feedName" value="$FeedUrl" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <clear />
    <!-- Umbraco packages (CMS, Search, Clean, Umbraco.AI) may come from either source:
         a prerelease or nightly build lives on the feed, a stable one on nuget.org. -->
    <packageSource key="$feedName">
      <package pattern="Umbraco" />
      <package pattern="Umbraco.*" />
      <package pattern="Clean" />
    </packageSource>
    <packageSource key="nuget.org">
      <package pattern="*" />
      <package pattern="Umbraco" />
      <package pattern="Umbraco.*" />
      <package pattern="Clean" />
    </packageSource>
  </packageSourceMapping>
</configuration>
"@
}

$configContent | Out-File -FilePath $nugetConfig -Encoding utf8 -Force

# Newest version of a package on nuget.org whose major is one of the given majors, preferring
# a stable release and falling back to a prerelease. A NuGet float such as "18.*" can't do
# this: when no 18.x exists it silently resolves to a higher major.
function Get-NewestVersion {
    param([string]$PackageName, [int[]]$Majors)
    $index = Invoke-RestMethod "https://api.nuget.org/v3-flatcontainer/$($PackageName.ToLowerInvariant())/index.json"
    $candidates = $index.versions | Where-Object { $Majors -contains [int]($_ -split '\.')[0] }
    $stable = @($candidates | Where-Object { $_ -notmatch '-' })
    $pool = if ($stable.Count) { $stable } else { @($candidates) }
    $pool | Sort-Object { [System.Management.Automation.SemanticVersion]$_ } | Select-Object -Last 1
}

# Step 5: Install Clean starter kit
# Clean 7.x and 8.x target CMS 17 and 18 (CMS major minus 10); from CMS 19 Clean's major
# matches the CMS major. Look for both, so a new line needs no change here.
$CleanVersion = Get-NewestVersion "Clean" @($VersionMajor, ($VersionMajor - 10))
if (-not $CleanVersion) {
    Write-Host "ERROR: No Clean starter kit found for Umbraco v$VersionMajor on nuget.org" -ForegroundColor Red
    exit 1
}
Write-Host "Installing Clean starter kit $CleanVersion for Umbraco v$VersionMajor..." -ForegroundColor Green
dotnet add package Clean --version $CleanVersion

# Step 6: Move the CMS packages to the newest release in this major
# The template pins the CMS at its own version (the line's lowest supported one), but Clean
# and the Umbraco.AI packages can need a later minor. Mixing the two leaves part of the CMS on
# the old version and part on the new one, and the site fails to start.
$projectFiles = @(Get-ChildItem -Filter *.csproj) + @(Get-ChildItem -Filter Directory.Packages.props -ErrorAction SilentlyContinue)
foreach ($cmsPackage in @("Umbraco.Cms", "Umbraco.Cms.DevelopmentMode.Backoffice")) {
    if ($projectFiles | Select-String -SimpleMatch "`"$cmsPackage`"" -Quiet) {
        $cmsVersion = Get-NewestVersion $cmsPackage @($VersionMajor)
        if ($cmsVersion) {
            Write-Host "Updating $cmsPackage to $cmsVersion..." -ForegroundColor Green
            dotnet add package $cmsPackage --version $cmsVersion
        }
    }
}

Pop-Location

# Step 7: Install Umbraco.AI packages from feed
Write-Host "Installing Umbraco.AI packages from $Feed feed..." -ForegroundColor Green
Push-Location "demos\v$VersionMajor\$SiteName"

# Float to the highest version within this major, so a v17 checkout never installs v18+
# packages. Nightly/prereleases feeds publish most packages as continuous prerelease builds
# (e.g. "17.0.2--preview.N.gHASH"), so float through prerelease identifiers there; the
# release feed only ever carries stable versions.
$VersionFloat = if ($Feed -eq "release") { "$VersionMajor.*" } else { "$VersionMajor.*-*" }

function Install-Package {
    param([string]$PackageName)
    Write-Host "  Installing $PackageName..." -ForegroundColor Gray
    dotnet add package $PackageName --version $VersionFloat
}

# Install Core first to establish the version baseline
Install-Package "Umbraco.AI.Core"

# Core meta-package (includes Startup + Web.StaticAssets)
Install-Package "Umbraco.AI"

# Provider packages
Install-Package "Umbraco.AI.OpenAI"
Install-Package "Umbraco.AI.Anthropic"
Install-Package "Umbraco.AI.DeepSeek"
Install-Package "Umbraco.AI.Google"
Install-Package "Umbraco.AI.Amazon"
Install-Package "Umbraco.AI.Alibaba"
Install-Package "Umbraco.AI.MicrosoftFoundry"
Install-Package "Umbraco.AI.FireworksAI"
Install-Package "Umbraco.AI.HuggingFace"
Install-Package "Umbraco.AI.Mistral"
Install-Package "Umbraco.AI.Moonshot"
Install-Package "Umbraco.AI.OpenRouter"
Install-Package "Umbraco.AI.TogetherAI"
Install-Package "Umbraco.AI.ZAI"
Install-Package "Umbraco.AI.TypeSafe"
Install-Package "Umbraco.AI.Cloudflare"

# Add-on packages (includes Startup + Web.StaticAssets)
Install-Package "Umbraco.AI.Prompt"
Install-Package "Umbraco.AI.Agent"

# Search add-on
Install-Package "Umbraco.AI.Search"

# Agent Copilot (frontend-only static assets)
Install-Package "Umbraco.AI.Agent.Copilot"

# Agent Copilot Workspace (full-section persisted chat; pulls the Conversations backend)
Install-Package "Umbraco.AI.Agent.Copilot.Workspace"

Pop-Location

Write-Host ""
Write-Host "=== Setup Complete! ===" -ForegroundColor Green
Write-Host ""
Write-Host "Site location: demos\v$VersionMajor\$SiteName" -ForegroundColor Cyan
Write-Host ""
Write-Host "Credentials:" -ForegroundColor Yellow
Write-Host "  Email: admin@example.com"
Write-Host "  Password: password1234"
Write-Host ""
Write-Host "Next steps:" -ForegroundColor Yellow
Write-Host "  1. cd demos\v$VersionMajor\$SiteName"
Write-Host "  2. dotnet run"
Write-Host "  3. Open https://localhost:44355 in your browser"
Write-Host ""
Write-Host "Note: All packages were installed from the $Feed feed:" -ForegroundColor Gray
Write-Host "  $FeedUrl" -ForegroundColor Gray
Write-Host ""

# Restore original directory
Pop-Location
