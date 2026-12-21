#!/bin/bash
# Package Test Site Setup Script
# Creates a fresh Umbraco site with all Umbraco.AI packages from nightly/prerelease/release feeds

set -e

# Default values
SITE_NAME="Umbraco.AI.PackageTestSite"
FEED="nightly"
SKIP_TEMPLATE_INSTALL=false
FORCE=false

# Feed URLs (a case statement rather than an associative array, so the script runs on the
# bash 3.2 that macOS ships)
feed_url() {
    case "$1" in
        nightly) echo "https://www.myget.org/F/umbraconightly/api/v3/index.json" ;;
        prereleases) echo "https://www.myget.org/F/umbracoprereleases/api/v3/index.json" ;;
        release) echo "https://api.nuget.org/v3/index.json" ;;
    esac
}

# Determine repository root (parent of scripts folder)
SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" &>/dev/null && pwd )"
REPO_ROOT="$( cd "$SCRIPT_DIR/.." &>/dev/null && pwd )"

# Change to repository root to ensure consistent behavior
cd "$REPO_ROOT" || exit 1

# Parse arguments
while [[ $# -gt 0 ]]; do
    case $1 in
        --name|-n)
            SITE_NAME="$2"
            shift 2
            ;;
        --name=*)
            SITE_NAME="${1#*=}"
            shift
            ;;
        --feed|--feed=*)
            if [[ "$1" == --feed=* ]]; then
                FEED="${1#*=}"
                shift
            else
                FEED="$2"
                shift 2
            fi
            if [[ "$FEED" != "nightly" && "$FEED" != "prereleases" && "$FEED" != "release" ]]; then
                echo "Error: --feed must be 'nightly', 'prereleases', or 'release'"
                exit 1
            fi
            ;;
        --skip-template-install|-s)
            SKIP_TEMPLATE_INSTALL=true
            shift
            ;;
        --force|-f)
            FORCE=true
            shift
            ;;
        --help|-h)
            echo "Usage: $0 [OPTIONS]"
            echo ""
            echo "Options:"
            echo "  -n, --name SITENAME              Site name (default: Umbraco.AI.PackageTestSite)"
            echo "      --feed FEED                  Feed to use: 'nightly', 'prereleases', or 'release' (default: nightly)"
            echo "  -s, --skip-template-install      Skip reinstalling Umbraco.Templates"
            echo "  -f, --force                      Recreate site if it already exists"
            echo "  -h, --help                       Show this help message"
            exit 0
            ;;
        *)
            echo "Unknown option: $1"
            echo "Use --help for usage information"
            exit 1
            ;;
    esac
done

# Set feed URL based on selection
FEED_URL="$(feed_url "$FEED")"

# Detect major version from the Umbraco.Cms.Core lower bound in Directory.Packages.props
PACKAGES_PROPS_PATH="$REPO_ROOT/Directory.Packages.props"
if [ ! -f "$PACKAGES_PROPS_PATH" ]; then
    echo "ERROR: Could not find $PACKAGES_PROPS_PATH" >&2
    exit 1
fi
TEMPLATE_VERSION=$(grep -oE 'Include="Umbraco\.Cms\.Core" Version="\[[^,]+,' "$PACKAGES_PROPS_PATH" | grep -oE '\[[^,]+,' | tr -d '[,')
if [ -z "$TEMPLATE_VERSION" ]; then
    echo "ERROR: Could not find Umbraco.Cms.Core version range in $PACKAGES_PROPS_PATH" >&2
    exit 1
fi
VERSION_MAJOR=$(echo "$TEMPLATE_VERSION" | cut -d. -f1)

echo "========================================="
echo "Umbraco.AI Feed Test Site Setup"
echo "========================================="
echo "Working directory: $REPO_ROOT"
echo "Feed: $FEED ($FEED_URL)"
echo "Site name: $SITE_NAME"
echo "Version: v$VERSION_MAJOR (from Directory.Packages.props)"
echo ""

# Check if specific site folder already exists
SITE_PATH="demos/v${VERSION_MAJOR}/$SITE_NAME"
if [ -d "$SITE_PATH" ] && [ "$FORCE" = false ]; then
    echo "Site folder '$SITE_PATH' already exists. Use --force to recreate."
    exit 0
fi

# Clean up existing site if Force
if [ "$FORCE" = true ] && [ -d "$SITE_PATH" ]; then
    echo "Removing existing site folder '$SITE_PATH'..."
    rm -rf "$SITE_PATH"
fi

# Nothing below touches machine-wide state, so several sites (on different version lines)
# can be set up at once: templates go in a folder per version line, and each site restores
# into its own package folder (see nuget.config below), so no shared cache is cleared.

# Step 1: Install Umbraco templates into this version line's own template folder
TEMPLATE_HIVE="$REPO_ROOT/demos/v${VERSION_MAJOR}/.templates"
if [ "$SKIP_TEMPLATE_INSTALL" = false ] || [ ! -d "$TEMPLATE_HIVE" ]; then
    # TEMPLATE_VERSION already set above from Directory.Packages.props
    echo "Installing Umbraco templates ($TEMPLATE_VERSION) into $TEMPLATE_HIVE..."
    if echo "$TEMPLATE_VERSION" | grep -q '-'; then
        echo "NOTE: Prerelease template ($TEMPLATE_VERSION) requires the umbracoprereleases MyGet source."
    fi
    dotnet new install "Umbraco.Templates::${TEMPLATE_VERSION}" --force --debug:custom-hive "$TEMPLATE_HIVE"
fi

# Step 2: Create demo folder
echo "Creating demo folder 'demos/v${VERSION_MAJOR}'..."
mkdir -p "demos/v${VERSION_MAJOR}"

# Step 3: Create the Umbraco site
echo "Creating Umbraco site '$SITE_NAME'..."
pushd "demos/v${VERSION_MAJOR}" > /dev/null
dotnet new umbraco --force -n "$SITE_NAME" --friendly-name "Administrator" --email "admin@example.com" --password "password1234" --development-database-type SQLite --debug:custom-hive "$TEMPLATE_HIVE"
popd > /dev/null

# Step 4: Configure NuGet sources and PackageSourceMapping
echo "Configuring NuGet sources and package routing..."
pushd "demos/v${VERSION_MAJOR}/$SITE_NAME" > /dev/null

# Determine feed name
case "$FEED" in
    "nightly")
        FEED_NAME="UmbracoNightly"
        ;;
    "prereleases")
        FEED_NAME="UmbracoPreReleases"
        ;;
    "release")
        FEED_NAME="NuGet.org"
        ;;
esac

# Create complete nuget.config with sources and PackageSourceMapping
# For release feed, use simpler config (NuGet.org only)
if [ "$FEED" = "release" ]; then
    echo "Creating nuget.config for NuGet.org..."
    cat > nuget.config << NUGET_EOF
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
NUGET_EOF
else
    echo "Creating nuget.config with package source mapping..."
    cat > nuget.config << NUGET_EOF
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <config>
    <add key="globalPackagesFolder" value=".nuget/packages" />
  </config>
  <packageSources>
    <clear />
    <add key="$FEED_NAME" value="$FEED_URL" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <clear />
    <!-- Umbraco packages (CMS, Search, Clean, Umbraco.AI) may come from either source:
         a prerelease or nightly build lives on the feed, a stable one on nuget.org. -->
    <packageSource key="$FEED_NAME">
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
NUGET_EOF
fi

popd > /dev/null

pushd "demos/v${VERSION_MAJOR}/$SITE_NAME" > /dev/null

# Print the newest version of a package on nuget.org whose major is one of the given majors,
# preferring a stable release and falling back to a prerelease. A NuGet float such as "18.*"
# can't do this: when no 18.x exists it silently resolves to a higher major.
# Usage: newest_version <package> <major>...
newest_version() {
    local package="$1"; shift
    local versions major_pattern
    versions=$(curl -fsSL "https://api.nuget.org/v3-flatcontainer/$(echo "$package" | tr '[:upper:]' '[:lower:]')/index.json" \
        | grep -oE '"[0-9]+\.[0-9]+\.[0-9]+[^"]*"' | tr -d '"')
    major_pattern="^($(echo "$@" | tr ' ' '|'))\."
    versions=$(echo "$versions" | grep -E "$major_pattern")
    { echo "$versions" | grep -v -e '-' || echo "$versions"; } | grep . | sort -V | tail -n 1
}

# Step 5: Install Clean starter kit
# Clean 7.x and 8.x target CMS 17 and 18 (CMS major minus 10); from CMS 19 Clean's major
# matches the CMS major. Look for both, so a new line needs no change here.
CLEAN_VERSION=$(newest_version Clean "$VERSION_MAJOR" "$((VERSION_MAJOR - 10))")
if [ -z "$CLEAN_VERSION" ]; then
    echo "ERROR: No Clean starter kit found for Umbraco v${VERSION_MAJOR} on nuget.org" >&2
    exit 1
fi
echo "Installing Clean starter kit $CLEAN_VERSION for Umbraco v${VERSION_MAJOR}..."
dotnet add package Clean --version "$CLEAN_VERSION"

# Step 6: Move the CMS packages to the newest release in this major
# The template pins the CMS at its own version (the line's lowest supported one), but Clean
# and the Umbraco.AI packages can need a later minor. Mixing the two leaves part of the CMS on
# the old version and part on the new one, and the site fails to start.
for cms_package in Umbraco.Cms Umbraco.Cms.DevelopmentMode.Backoffice; do
    if grep -qs "\"$cms_package\"" ./*.csproj Directory.Packages.props; then
        cms_version=$(newest_version "$cms_package" "$VERSION_MAJOR")
        if [ -n "$cms_version" ]; then
            echo "Updating $cms_package to $cms_version..."
            dotnet add package "$cms_package" --version "$cms_version"
        fi
    fi
done

popd > /dev/null

# Step 7: Install Umbraco.AI packages from feed
echo "Installing Umbraco.AI packages from $FEED feed..."
pushd "demos/v${VERSION_MAJOR}/$SITE_NAME" > /dev/null

# Float to the highest version within this major. Nightly/prereleases feeds publish most
# packages as continuous prerelease builds (e.g. "17.0.2--preview.N.gHASH"), so float through
# prerelease identifiers there; the release feed only ever carries stable versions.
if [ "$FEED" = "release" ]; then
    VERSION_FLOAT="${VERSION_MAJOR}.*"
else
    VERSION_FLOAT="${VERSION_MAJOR}.*-*"
fi

# Install Core first to establish the version baseline
echo "  Installing Umbraco.AI.Core..."
dotnet add package Umbraco.AI.Core --version "$VERSION_FLOAT"

# Core meta-package (includes Startup + Web.StaticAssets)
echo "  Installing Umbraco.AI..."
dotnet add package Umbraco.AI --version "$VERSION_FLOAT"

# Provider packages
echo "  Installing Umbraco.AI.OpenAI..."
dotnet add package Umbraco.AI.OpenAI --version "$VERSION_FLOAT"

echo "  Installing Umbraco.AI.Anthropic..."
dotnet add package Umbraco.AI.Anthropic --version "$VERSION_FLOAT"

echo "  Installing Umbraco.AI.DeepSeek..."
dotnet add package Umbraco.AI.DeepSeek --version "$VERSION_FLOAT"

echo "  Installing Umbraco.AI.Google..."
dotnet add package Umbraco.AI.Google --version "$VERSION_FLOAT"

echo "  Installing Umbraco.AI.Amazon..."
dotnet add package Umbraco.AI.Amazon --version "$VERSION_FLOAT"

echo "  Installing Umbraco.AI.Alibaba..."
dotnet add package Umbraco.AI.Alibaba --version "$VERSION_FLOAT"

echo "  Installing Umbraco.AI.MicrosoftFoundry..."
dotnet add package Umbraco.AI.MicrosoftFoundry --version "$VERSION_FLOAT"

echo "  Installing Umbraco.AI.FireworksAI..."
dotnet add package Umbraco.AI.FireworksAI --version "$VERSION_FLOAT"

echo "  Installing Umbraco.AI.HuggingFace..."
dotnet add package Umbraco.AI.HuggingFace --version "$VERSION_FLOAT"

echo "  Installing Umbraco.AI.Mistral..."
dotnet add package Umbraco.AI.Mistral --version "$VERSION_FLOAT"

echo "  Installing Umbraco.AI.Moonshot..."
dotnet add package Umbraco.AI.Moonshot --version "$VERSION_FLOAT"

echo "  Installing Umbraco.AI.OpenRouter..."
dotnet add package Umbraco.AI.OpenRouter --version "$VERSION_FLOAT"

echo "  Installing Umbraco.AI.TogetherAI..."
dotnet add package Umbraco.AI.TogetherAI --version "$VERSION_FLOAT"

echo "  Installing Umbraco.AI.ZAI..."
dotnet add package Umbraco.AI.ZAI --version "$VERSION_FLOAT"

echo "  Installing Umbraco.AI.TypeSafe..."
dotnet add package Umbraco.AI.TypeSafe --version "$VERSION_FLOAT"

echo "  Installing Umbraco.AI.Cloudflare..."
dotnet add package Umbraco.AI.Cloudflare --version "$VERSION_FLOAT"

# Add-on packages (includes Startup + Web.StaticAssets)
echo "  Installing Umbraco.AI.Prompt..."
dotnet add package Umbraco.AI.Prompt --version "$VERSION_FLOAT"

echo "  Installing Umbraco.AI.Agent..."
dotnet add package Umbraco.AI.Agent --version "$VERSION_FLOAT"

# Search add-on
echo "  Installing Umbraco.AI.Search..."
dotnet add package Umbraco.AI.Search --version "$VERSION_FLOAT"

# Agent Copilot (frontend-only static assets)
echo "  Installing Umbraco.AI.Agent.Copilot..."
dotnet add package Umbraco.AI.Agent.Copilot --version "$VERSION_FLOAT"

# Agent Copilot Workspace (full-section persisted chat; pulls the Conversations backend)
echo "  Installing Umbraco.AI.Agent.Copilot.Workspace..."
dotnet add package Umbraco.AI.Agent.Copilot.Workspace --version "$VERSION_FLOAT"

popd > /dev/null

echo ""
echo "========================================="
echo "Setup Complete!"
echo "========================================="
echo ""
echo "Site location: demos/v${VERSION_MAJOR}/$SITE_NAME"
echo ""
echo "Credentials:"
echo "  Email: admin@example.com"
echo "  Password: password1234"
echo ""
echo "Next steps:"
echo "  1. cd demos/v${VERSION_MAJOR}/$SITE_NAME"
echo "  2. dotnet run"
echo "  3. Open https://localhost:44355 in your browser"
echo ""
echo "Note: All packages were installed from the $FEED feed:"
echo "  $FEED_URL"
echo ""
