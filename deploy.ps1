# Builds both game versions and copies the runtime files to the local RimWorld Mods folder.
# -Skip16 leaves the 1.6 build as it is: the installed game is 1.7. Build 1.6 before a ticket round ends.
param([switch]$Skip16)
$ErrorActionPreference = "Stop"

# A git worktree lives outside the workspace, so RIMWORLD_SHARED_ROOT can point at the workspace's _Shared folder.
$sharedRoot = if ($env:RIMWORLD_SHARED_ROOT) { $env:RIMWORLD_SHARED_ROOT } else { Join-Path $PSScriptRoot "..\_Shared" }
. (Join-Path $sharedRoot "RimWorldModTools.ps1")

$project = Join-Path $PSScriptRoot "Source\BetterLookingOverlays.csproj"

if (-not $Skip16) {
    Invoke-RimWorldDotNetBuild -ProjectPath $project -BuildArguments @('/p:UseSharedCompilation=false', '/p:RimWorldVersion=1.6')
}

$folders = @("About", "1.6", "1.7", "Defs", "Patches", "Languages", "Textures", "Extras") |
    Where-Object { Test-Path -LiteralPath (Join-Path $PSScriptRoot $_) }

Invoke-RimWorldModDeploy `
    -ModName "BetterLookingOverlays" `
    -SourceRoot $PSScriptRoot `
    -BuildPath $project `
    -Configuration "Release" `
    -Folders $folders `
    -Files @("LoadFolders.xml") `
    -RemoveFilePatterns @("*.pdb")
