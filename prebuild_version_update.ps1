$projDir = $args[0]
$revisionNum = [int]$(git rev-list --count HEAD) + 191 # 190 is the number of commits in SVN when migrating to Git, then +1 for this commit
$assemblyInfo = $projDir + "Properties\AssemblyInfo.cs"
echo "Updating $assemblyInfo to revision number $revisionNum"

$encoding = [System.Text.Encoding]::GetEncoding(28591)
$content = $encoding.GetString([System.IO.File]::ReadAllBytes($assemblyInfo))
$updated = [System.Text.RegularExpressions.Regex]::Replace($content, '(\d+\.\d+\.\d+)\.\d+', "`$1.$revisionNum")

if ($updated -ne $content)
{
    [System.IO.File]::WriteAllBytes($assemblyInfo, $encoding.GetBytes($updated))
}