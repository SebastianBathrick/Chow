param([string]$DllPath, [string]$ProgramsPath, [string]$ResultsPath)

# Runs each program through ChowEngine in a fresh scope and writes one result per program, in the
# format runners.py describes: the program's log, '|||', then the error that ended it, if any.
Add-Type -Path $DllPath

$separator = "`n#####`n"
$programs = (Get-Content -Raw -Encoding utf8 $ProgramsPath) -split $separator

# Returns the error a script ends with, or an empty string.
function Invoke-Script([string]$Source, [Chow.ChowScope]$Scope) {
    try {
        [Chow.ChowEngine]::Run($Source, $Scope) | Out-Null
        return ""
    }
    catch {
        # PowerShell wraps the exception a .NET method throws.
        $exception = $_.Exception.InnerException
        if (-not $exception) { $exception = $_.Exception }

        if ($exception -is [Chow.Interpreter.Exceptions.ChowException]) {
            # "ErrorName: description on line N" without the line, as CPython's runner prints it.
            return $exception.Message -replace ' on line \d+( in [\w.]+)?$', ''
        }

        # Scripts must never raise a raw .NET exception, so this always counts as a mismatch.
        return "INTERNAL $($exception.GetType().FullName): $($exception.Message)"
    }
}

# Adds the modules of a program to the scope and returns its scripts. runners.py describes the format.
function Add-Modules([string]$Program, [Chow.ChowScope]$Scope) {
    $containers = @{ '' = $Scope }

    foreach ($part in ($Program -split '(?m)^#### ' | Where-Object { $_ })) {
        $header, $source = $part -split "`n", 2
        $kind, $name = $header.Trim() -split ' '

        if ($kind -eq 'script') {
            $source
            continue
        }

        # The generator lists a package before the modules in it.
        $dot = $name.LastIndexOf('.')
        $parent = if ($dot -lt 0) { '' } else { $name.Substring(0, $dot) }
        $shortName = $name.Substring($dot + 1)

        # minimize.py can have removed the package.
        if (-not $containers.ContainsKey($parent)) { continue }

        $code = [Chow.ChowEngine]::Compile($source)
        $module = if ($kind -eq 'package') { [Chow.ChowPackage]::new($shortName, $code) } else { [Chow.ChowModule]::new($code) }

        $containers[$parent][$shortName] = $module
        $containers[$name] = $module
    }
}

$results = foreach ($program in $programs) {
    $scope = [Chow.ChowScope]::new()
    $scripts = if ($program.StartsWith('#### ')) { @(Add-Modules $program $scope) } else { , $program }
    $failures = foreach ($script in $scripts) { Invoke-Script $script $scope }

    "$($scope['log'])|||$($failures -join '; ')"
}

[System.IO.File]::WriteAllText($ResultsPath, ($results -join $separator))
