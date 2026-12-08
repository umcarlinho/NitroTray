# NitroTray

Alternativa leve ao NitroSense para o **Acer Nitro V 15 ANV15-51** (i7-13620H).
Fica na bandeja do Windows e controla **modo de operação**, **ventoinhas** e
mostra **temperaturas/RPM** em tempo real.

## Instalar no Windows

Baixe `NitroTray-<versão>-win-x64.msi` na aba **Releases** e execute-o.
O pacote instala o aplicativo e o auxiliar da tecla Nitro em `Arquivos de Programas\NitroTray`,
inclui o runtime .NET e cria o atalho **NitroTray** no menu Iniciar.
O auxiliar `NitroKey.exe` inicia no próximo login. Para usar a tecla imediatamente,
abra o auxiliar uma vez na pasta instalada. O aplicativo principal pede UAC ao abrir.
O instalador não desinstala o NitroSense nem altera configurações do firmware.

O MSI não tem assinatura de editor. Para conferir o download, compare
`(Get-FileHash .\NitroTray-1.0.0-win-x64.msi).Hash` com o arquivo `.sha256` da mesma release.

Não instala driver, serviço nem kernel module: usa a mesma interface ACPI-WMI
(`AcerGamingFunction`) que o NitroSense usa por baixo.

## O que faz

- **Modos de operação** suportados pelo firmware: Silencioso, Equilibrado,
  Desempenho e Eco. O modo atual é lido do hardware (não é um estado só do app).
- **Ventoinhas**: Automático, Máximo e Manual (CPU e GPU, 30–100%).
- **Telemetria**: temperatura de CPU, GPU e sensor do chassi, além do RPM real
  das ventoinhas.
- **Bateria e USB**: limite de carga de 80% e alimentação USB com o notebook
  desligado, com corte em 10%, 20% ou 30% de bateria restante.
- **Tecla Nitro**: abre o aplicativo ou traz a janela existente para frente.
- **Bandeja**: menu com modos, ventoinhas e temperaturas; a janela pode ser
  fechada e o app continua rodando na bandeja.

## Requisitos

- Windows 10/11 x64.
- Acer Nitro V 15 **ANV15-51** (ou outro modelo Nitro/Predator que exponha a
  mesma classe WMI).
- .NET 10 Desktop Runtime apenas para a versão portátil dependente do runtime.
- Executar **como administrador** — o manifesto já solicita elevação via UAC.

## Como usar

1. Execute `NitroTray.exe` e confirme o UAC.
2. Escolha o modo e o comportamento das ventoinhas.
3. Feche a janela (ou clique em **−**) para manter na bandeja.
4. Para sair de verdade: botão direito no ícone da bandeja → **Sair**.

Se você abrir o executável de novo com o app já ativo, a janela existente é
trazida para frente (uma segunda instância não é criada).

A janela se ajusta à altura do conteúdo; o painel de controle manual aparece
somente quando o modo **Manual** está selecionado, e as ventoinhas mudam de
velocidade assim que você solta o controle deslizante.

Na primeira execução o ícone pode ficar na área de ícones ocultos da bandeja
(a setinha `^`). Arraste-o para a barra se quiser deixá-lo sempre visível.

Para uma cópia portátil compilada localmente, o executável pode estar em `dist/NitroTray.exe`.

## Segurança

- Todas as escritas passam pelo firmware da Acer e são **verificadas por
  leitura de retorno**. Se o firmware recusar ou não aplicar, o app reverte a
  seleção e mostra o erro.
- As chamadas WMI são **serializadas**. O firmware compartilha o caminho SMM
  entre os métodos e chamadas concorrentes podem corromper respostas.
- O controle manual tem mínimo de **30%** para evitar parada acidental das
  ventoinhas. O firmware aceita 0–100%, mas o app limita a faixa segura.
- O app não altera RGB, voltagem, overclock ou limites de energia.

## Limitações conhecidas

- Sem RGB / iluminação do teclado (não exposto nesta máquina).
- Sem curva de ventoinha personalizada nem perfis por jogo.
- **Turbo não existe** neste modelo: a máscara de modos é `0x53`
  (Silencioso, Equilibrado, Desempenho, Eco).
- Quando a dGPU está desligada, a temperatura da GPU vem `0`; a interface mostra
  `—`.
- No login inicia apenas o auxiliar da tecla; o painel abre sob demanda.
- NitroSense e NitroTray podem coexistir, mas evite aplicar ajustes nos dois ao
  mesmo tempo.

## Compilar

Requer o SDK do .NET 10 (testado com `10.0.404`).

```powershell
dotnet build NitroTray.slnx -c Release
```

O executável de teste fica em
`src/NitroTray/bin/Release/net10.0-windows/NitroTray.exe`.

## Publicar

### Gerar o instalador e lançar no GitHub

Em Windows x64, com SDK .NET 10 e acesso ao NuGet:

```powershell
.\scripts\build-installer.ps1 -Version 1.0.0
```

O script restaura o WiX pelo NuGet e grava o MSI e seu SHA-256 em `artifacts/`.
Use uma versão maior para atualizar uma instalação anterior. Para distribuir:

1. Envie o conteúdo **desta pasta** como raiz do repositório no GitHub (incluindo
   `.github/`, sem `bin/`, `obj/`, `dist/` ou `artifacts/`).
2. Para testar sem publicar, use **Actions → Instalador Windows → Run workflow**.
3. Para lançar, crie e envie a tag correspondente, por exemplo `git tag v1.0.0`
   e `git push origin v1.0.0`. O workflow cria um **rascunho de release** com o
   MSI e o checksum. Revise as notas em **Releases** e clique em **Publish release**.

### Gerar somente o aplicativo portátil

Framework-dependent (menor; exige o Desktop Runtime instalado):

```powershell
dotnet publish src/NitroTray/NitroTray.csproj -c Release -r win-x64 `
  --self-contained false -p:PublishSingleFile=true -o dist
```

Autossuficiente (não exige runtime instalado; arquivo maior):

```powershell
dotnet publish src/NitroTray/NitroTray.csproj -c Release -r win-x64 `
  --self-contained true -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true -o dist
```

## Diagnóstico

O app tem dois modos de teste embutidos (pare o app antes de usá-los):

```powershell
# Aplica Quiet, fans no máximo e manual 35/36, verifica por leitura de retorno
# e restaura o estado original. Faz barulho por alguns segundos.
.\NitroTray.exe --self-test

# Grava a árvore visual da janela e um PNG em %LOCALAPPDATA%\NitroTray
.\NitroTray.exe --dump-ui
```

Arquivos de apoio em `%LOCALAPPDATA%\NitroTray`:

| Arquivo | Conteúdo |
|---|---|
| `startup.log` | traços da última inicialização (última execução) |
| `self-test.log` | relatório do último `--self-test` |
| `ui-dump.txt` / `ui-dump.png` | árvore visual e captura geradas por `--dump-ui` |
| `error.log` | exceções não tratadas da interface |

## Como funciona (protocolo testado nesta máquina)

Classe WMI: `root\WMI:AcerGamingFunction`
(GUID `7A4DDFE7-5B5D-40B4-8595-4408E0CC7F56`, "Gaming Function v2.93").

| Operação | Método WMI | Entrada | Resposta |
|---|---|---|---|
| Sensores | 5 `GetGamingSysInfo` | `cmd \| (id << 8)`; cmd 0 = máscara, cmd 1 = leitura | status no byte 0, valor nos bytes 1–2 |
| Modo atual / máscara | 23 `GetGamingMiscSetting` | índice `0x0B` / `0x0A` | valor no byte 1 |
| Definir modo | 22 `SetGamingMiscSetting` | `0x0B \| (modo << 8)` | status `0` = ok |
| Ventoinhas (estado) | 15 `GetGamingFanBehavior` | bitmap `0x09` (fan 1 = bit 0, fan 4 = bit 3) | 2 bits por fan |
| Ventoinhas (definir) | 14 `SetGamingFanBehavior` | bitmap + modo em `16 + 2·bit` (1 auto, 2 máx, 3 manual) | status `0` = ok |
| Velocidade | 17/16 `Get/SetGamingFanSpeed` | fan id (1 CPU, 4 GPU) + percentual no byte 1 | status `0` = ok |

Valores medidos no ANV15-51:

- Máscara de sensores: `0x0227` (CPU temp, CPU RPM, sistema, GPU RPM, GPU temp).
- Modos suportados: `0x53`.
- Escrita manual validada com leitura de retorno (42%/44%) e RPM real
  (~7.500 RPM no máximo, ~3.700 RPM em automático).

## Solução de problemas

- **“Não foi possível acessar a interface AcerGamingFunction”**: execute como
  administrador. Tokens de integridade média não recebem acesso ao WMI.
- **Erro ao aplicar**: veja a barra de status. O app reverte a seleção quando o
  firmware recusa.
- **Log de erros**: `%LOCALAPPDATA%\NitroTray\error.log`.
- **Desinstalar o MSI**: feche o painel pela bandeja e remova **NitroTray** em
  **Configurações → Aplicativos**. O Windows remove o programa, o atalho e a
  entrada de inicialização instalada. Os logs pessoais ficam em `%LOCALAPPDATA%\NitroTray`.

## Estrutura

```
NitroTray.slnx
src/NitroTray.Core/        # camada WMI (AcerGaming, modelos)
src/NitroTray/             # app WPF + ícone de bandeja
tools/NitroProbe/          # probe elevado de validação dos setters
tools/NitroKey/            # auxiliar da tecla Nitro
installer/                 # projeto WiX do MSI
scripts/build-installer.ps1 # build local e de CI
.github/workflows/         # empacotamento e GitHub Releases
```
