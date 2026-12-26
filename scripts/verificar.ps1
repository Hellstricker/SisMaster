<#
.SYNOPSIS
  Verifica o projeto de ponta a ponta: build, testes (inclusive os que usam banco), front e subida do zero no Docker.
.DESCRIPTION
  Sobe um ambiente ISOLADO (projeto Docker sismaster-teste, banco vazio, portas 3300/5400/1634, volume descartavel)
  e roda, nesta ordem: dotnet build, dotnet test (os testes com banco usam o SQL Server desse ambiente), build e lint
  do front, teste simples da API/nginx e, se existir, o teste ponta a ponta (Playwright). No fim apaga o ambiente.
  Nao toca no ambiente de uso diario nem nos seus dados.
.PARAMETER SemDocker
  Nao sobe o Docker. Os testes com banco usam o SQL Server do .env (se SA_PASSWORD existir) ou sao dispensados.
.PARAMETER SemE2E
  Pula o teste ponta a ponta no navegador.
.PARAMETER ManualFiltro
  Com -SoManual, roda so o arquivo de capturas cujo nome contem o texto (ex.: layout-mesario ou capturar-telas). Vazio = todos.
.PARAMETER SoManual
  Nao verifica nada: sobe o mesmo ambiente isolado, gera as capturas de tela do manual da diretoria (docs/manual/telas, com dados ficticios)
  e apaga o ambiente. Ignora build, testes, front e o teste ponta a ponta.
#>
param([switch]$SemDocker, [switch]$SemE2E, [switch]$SoManual, [string]$ManualFiltro = '')

$ErrorActionPreference = 'Stop'
# Com NO_COLOR e FORCE_COLOR juntos (alguns terminais; o Playwright define FORCE_COLOR), o Node avisa no stderr e o script tomaria o aviso por erro.
Remove-Item Env:FORCE_COLOR, Env:NO_COLOR -ErrorAction SilentlyContinue
. "$PSScriptRoot\lib.ps1"
$inicio = Get-Date
$stackNoAr = $false
Push-Location $script:Raiz
try {
    if (-not $SoManual) {
    Passo '1/6 dotnet build'
    Executar 'dotnet' @('build', 'backend/SisMaster.slnx', '--nologo', '-v', 'q')
    }

    if ($SemDocker) {
        Importar-DotEnv
        if ($env:SA_PASSWORD) {
            $porta = if ($env:DB_PORT) { $env:DB_PORT } else { '1433' }
            $env:SISMASTER_TESTE_SQLSERVER = "Server=localhost,$porta;User Id=sa;Password=$($env:SA_PASSWORD);TrustServerCertificate=True"
            Write-Host 'Testes com banco: usando o SQL Server do .env (bancos temporarios, apagados ao fim).' -ForegroundColor Yellow
        } else {
            $env:SISMASTER_TESTE_SEM_BANCO = '1'
            Write-Host 'Testes com banco DISPENSADOS (sem SA_PASSWORD).' -ForegroundColor Yellow
        }
    } else {
        Passo '2/6 Docker do zero (ambiente isolado, banco vazio)'
        Subir-StackTeste
        $stackNoAr = $true
        $env:SISMASTER_TESTE_SQLSERVER = 'Server=localhost,1634;User Id=sa;Password=Teste#Verif2026x;TrustServerCertificate=True'
    }

    if (-not $SoManual) {
    Passo '3/6 dotnet test'
    Executar 'dotnet' @('test', 'backend/SisMaster.slnx', '--nologo')

    Passo '4/6 front: npm ci + build + lint'
    Push-Location 'frontend/admin'
    try {
        if (-not (Test-Path 'node_modules')) { Executar 'npm' @('ci') }
        Executar 'npm' @('run', 'build')
        Executar 'npm' @('run', 'lint')
    } finally { Pop-Location }
    }

    if ($stackNoAr -and $SoManual) {
        Passo 'Manual: capturas de tela com dados ficticios'
        $env:E2E_BASE_URL = 'http://localhost:3300'
        $env:E2E_ADMIN_EMAIL = $env:ADMIN_EMAIL; $env:E2E_ADMIN_SENHA_INICIAL = $env:ADMIN_SENHA_INICIAL
        Push-Location 'e2e'
        try {
            if (-not (Test-Path 'node_modules')) { Executar 'npm' @('ci') }
            Executar 'npx' @('playwright', 'install', 'chromium')
            $argsManual = @('playwright', 'test', '-c', 'manual/playwright.config.ts')
            if ($ManualFiltro) { $argsManual += $ManualFiltro }
            Executar 'npx' $argsManual
        } finally { Pop-Location }
    } elseif ($stackNoAr) {
        Passo '5/6 API e front no ar (banco vazio, migrations aplicadas)'
        # sem login a API recusa (401); com o login do administrador de teste responde
        $semToken = try { (Invoke-WebRequest -Uri 'http://localhost:3300/api/associacoes' -UseBasicParsing).StatusCode } catch { [int]$_.Exception.Response.StatusCode }
        if ($semToken -ne 401) { throw "GET /api/associacoes sem login devolveu $semToken (esperado 401)" }
        $corpo = @{ email = $env:ADMIN_EMAIL; password = $env:ADMIN_SENHA_INICIAL } | ConvertTo-Json
        $login = Invoke-RestMethod -Uri 'http://localhost:3300/api/identidade/autenticar' -Method Post -Body $corpo -ContentType 'application/json'
        # O administrador de teste ainda tem senha temporária: com ela a API só aceita a troca de senha e recusa o resto (403).
        $comSenhaTemporaria = try { (Invoke-WebRequest -Uri 'http://localhost:3300/api/associacoes' -Headers @{ Authorization = "Bearer $($login.accessToken)" } -UseBasicParsing).StatusCode } catch { [int]$_.Exception.Response.StatusCode }
        if ($comSenhaTemporaria -ne 403) { throw "GET /api/associacoes com senha temporaria devolveu $comSenhaTemporaria (esperado 403)" }
        $p = Invoke-WebRequest -Uri 'http://localhost:3300/admin/' -UseBasicParsing
        if ($p.StatusCode -ne 200) { throw "/admin/ devolveu $($p.StatusCode)" }
        Write-Host 'OK.'

        if (-not $SemE2E -and (Test-Path (Join-Path $script:Raiz 'e2e/package.json'))) {
            Passo '6/6 teste ponta a ponta (Playwright)'
            $env:E2E_BASE_URL = 'http://localhost:3300'
            $env:E2E_ADMIN_EMAIL = $env:ADMIN_EMAIL; $env:E2E_ADMIN_SENHA_INICIAL = $env:ADMIN_SENHA_INICIAL
            Push-Location 'e2e'
            try {
                if (-not (Test-Path 'node_modules')) { Executar 'npm' @('ci') }
                Executar 'npx' @('playwright', 'install', 'chromium')   # rapido quando ja esta instalado
                Executar 'npm' @('test')
            } finally { Pop-Location }
        }
    }
    $min = [math]::Round(((Get-Date) - $inicio).TotalMinutes, 1)
    Write-Host "`nTUDO VERDE em $min min." -ForegroundColor Green
} catch {
    Write-Host "`nFALHOU: $($_.Exception.Message)" -ForegroundColor Red
    exit 1
} finally {
    if ($stackNoAr) { Parar-StackTeste }
    Pop-Location
}
