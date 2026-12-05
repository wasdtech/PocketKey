$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'UpdateSigning.ps1')
$project = Split-Path $PSScriptRoot
New-OfflineUpdateKey (Join-Path $project '.signing/update-key.dpapi') (Join-Path $PSScriptRoot 'update-public.cer')
Write-Output 'Chave de atualização criada para o usuário atual. O certificado público está em updates.'
