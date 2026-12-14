# Local, heuristic preflight. Never print matching lines, credentials or paths.
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
Push-Location -LiteralPath (Split-Path -Parent $PSScriptRoot)
try {
    function Test-BattlePetsGitExit {
        if ($LASTEXITCODE -ne 0) { throw 'Git inventory command failed.' }
    }
    $pattern = @(
        '-----BEGIN ([A-Z0-9 ]+ )?PRIVATE KEY-----',
        'sk-[a-zA-Z0-9_-]{20,}',
        '(gh[pousr]_|github_pat_)[a-zA-Z0-9_]{20,}',
        'AIza[0-9A-Za-z_-]{32,}',
        '(AKIA|ASIA)[A-Z0-9]{16}',
        '(xai-|sk-ant-)[a-zA-Z0-9_-]{20,}',
        'https?://[^ /:@]+:[^ /@]+@',
        '(api[_-]?key|password|access[_-]?token|secret)[^a-zA-Z0-9]{0,4}[:=][^a-zA-Z0-9]{0,4}[a-zA-Z0-9_+-]{16,}',
        '[a-zA-Z]:[\\/]+Users[\\/]+[a-zA-Z0-9_-]+[\\/]'
    ) -join '|'
    $forbidden = '(^|/)(\.env(\..*)?|settings[^/]*\.json|usage[^/]*\.json|[^/]*_hp\.txt|[^/]*\.(pem|key|crx|pfx|p12|cer|log|sqlite[0-9]?|zip|rar|7z|exe|dll|ttf|woff2?|otf|mp3|gif|jpg|jpeg|webp|svg))$'
    $assets = @{}
    foreach ($item in (Get-Content -LiteralPath ASSETS.sha256)) {
        if ($item -cnotmatch '^([0-9a-f]{64})  (assets/[a-z0-9_./-]+|docs/images/(?:settings|battle|bubble)\.png)$') { throw 'Invalid SHA256 inventory.' }
        $name = $Matches[2]
        if ($name.Contains('..') -or $Matches[1] -ne (Get-FileHash -LiteralPath $name -Algorithm SHA256).Hash) {
            throw 'Asset hash mismatch.'
        }
        $assets[$name] = git hash-object -- $name
        Test-BattlePetsGitExit
    }
    # Reviewed renders from the previous UI. Only allow these exact files in past commits.
    $oldPreviews = @{
        'docs/images/battle.png' = @('c097295775b0b2373526203439ad3dca6e2bc29b','7667f49b79211e196aeee1d5991dcdbffda916b5','305887d72c818152dcba3d971198394449f835b8')
        'docs/images/bubble.png' = '76a6cccd9bbd76c0f42dfceb3ffcd2bdfb70e7db'
        'docs/images/settings.png' = 'e5467ffdd0466a49c82e3ff7c28a2780db3a52fd'
    }
    $commits = @(git rev-list --all)
    Test-BattlePetsGitExit
    if ($commits.Count -eq 0) { throw 'No Git history.' }
    if ((git rev-parse --is-shallow-repository) -ne 'false') { throw 'Fetch full history for this check.' }
    $messages = @(git log --all --format='%B')
    Test-BattlePetsGitExit
    if ($messages -match $pattern) { throw 'Review commit messages for possible secrets.' }
    foreach ($revision in @('INDEX') + $commits) {
        if ($revision -eq 'INDEX') {
            $entries = @(git ls-files -s)
        } else {
            $entries = @(git ls-tree -r $revision)
        }
        Test-BattlePetsGitExit
        foreach ($entry in $entries) {
            if ($entry -notmatch '^100(644|755) (?:blob )?([a-f0-9]+)(?: 0)?\t(.+)$') {
                throw 'Unexpected Git object, link or unresolved merge.'
            }
            $blob = $Matches[2]
            $path = $Matches[3]
            if ($path -match $forbidden) { throw 'Found a prohibited path in tracked history.' }
            if ($path -match '(^assets/|\.(png|wav|ico)$)') {
                if ($revision -ne 'INDEX' -and $oldPreviews[$path] -contains $blob) { continue }
                if (!$assets.ContainsKey($path) -or $assets[$path] -ne $blob) {
                    throw 'Review unapproved media in tracked history.'
                }
            }
        }
        if ($revision -eq 'INDEX') {
            git grep --cached -a -i -q -E -e $pattern --
        } else {
            git grep -a -i -q -E -e $pattern $revision --
        }
        if ($LASTEXITCODE -eq 0) { throw 'Potential sensitive text found in tracked history. Investigate privately.' }
        if ($LASTEXITCODE -ne 1) { throw 'History scan failed.' }
    }
    Write-Host "PASS  Tracked index and $($commits.Count) reachable commit(s), $($assets.Count) reviewed media entries"
}
finally { Pop-Location }
exit 0
