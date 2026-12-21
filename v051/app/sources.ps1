# Compile the isolated PoreLink 0.5 desktop and its embedded viewer.
$shared = $PSScriptRoot
$code = foreach ($part in 'BatchExport','Cif','Engine','Jobs','Lang','MainWindow','OpenViewer','Citation','Plot','ProfileReader','Program','SceneReader','Ui') {
    Join-Path $shared "$part.cs"
}
$code += (Join-Path $PSScriptRoot 'Contracts.cs'), (Join-Path $PSScriptRoot 'ViewerWindow.cs')
