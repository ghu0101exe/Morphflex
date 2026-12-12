if (!$env:MORPHFLEX_TEST_ROOT) {
    $env:MORPHFLEX_TEST_ROOT = if (Test-Path -LiteralPath 'D:\Morphflex_Data' -PathType Container) {
        'D:\Morphflex_Data\development-cache\fixtures'
    } else {
        Join-Path ([IO.Path]::GetTempPath()) 'Morphflex-fixtures'
    }
}
$morphflexTestRoot = [IO.Path]::GetFullPath($env:MORPHFLEX_TEST_ROOT)
