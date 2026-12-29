<#
  Génère les voix off françaises (WAV) listées dans Assets/StreamingAssets/Audio/audio_manifest.json
  avec la synthèse vocale locale de Windows (System.Speech, aucune connexion requise).
  Usage (PowerShell Windows 5.1) :  powershell -ExecutionPolicy Bypass -File Tools\GenerateVoiceOver.ps1
#>
param([string]$ProjectPath = (Split-Path -Parent $PSScriptRoot))

Add-Type -AssemblyName System.Speech
$manifestPath = Join-Path $ProjectPath "Assets\StreamingAssets\Audio\audio_manifest.json"
if (-not (Test-Path $manifestPath)) { Write-Error "Manifeste introuvable : $manifestPath"; exit 1 }
$manifest = Get-Content $manifestPath -Raw -Encoding UTF8 | ConvertFrom-Json

$synth = New-Object System.Speech.Synthesis.SpeechSynthesizer
$french = @($synth.GetInstalledVoices() | Where-Object { $_.Enabled -and $_.VoiceInfo.Culture.Name -like "fr-*" } | ForEach-Object { $_.VoiceInfo.Name })
if ($french.Count -eq 0) {
    Write-Error "Aucune voix française installée : Paramètres > Heure et langue > Voix > Ajouter des voix (Français)."
    exit 1
}
$second = $french[[Math]::Min(1, $french.Count - 1)]
$voices = @{ narrateur = $french[0]; temoin = $french[0]; regulateur = $second; secouriste = $second }
$format = New-Object System.Speech.AudioFormat.SpeechAudioFormatInfo(22050, [System.Speech.AudioFormat.AudioBitsPerSample]::Sixteen, [System.Speech.AudioFormat.AudioChannel]::Mono)
$outDir = Split-Path $manifestPath

foreach ($entry in $manifest.entries) {
    $out = Join-Path $outDir ($entry.id + ".wav")
    $voice = $voices[$entry.speaker]
    if (-not $voice) { $voice = $french[0] }
    $synth.SelectVoice($voice)
    $synth.Rate = 0
    $synth.SetOutputToWaveFile($out, $format)
    $synth.Speak($entry.text)
    $synth.SetOutputToNull()
    Write-Host ("OK  {0,-26} ({1})" -f $entry.id, $voice)
}
$synth.Dispose()
Write-Host "Voix off générées dans $outDir"
