# NitroTray

**O essencial do seu Acer Nitro, direto na bandeja do Windows.**

[![Última release](https://img.shields.io/github/v/release/umcarlinho/NitroTray?label=release)](https://github.com/umcarlinho/NitroTray/releases/latest)
![Windows 10/11 x64](https://img.shields.io/badge/Windows-10%2F11%20x64-0078D6)

O NitroSense funciona, mas custa caro em troca: instalador enorme, serviços e processos em segundo plano, janela pesada e uma parafernália de recursos que você quase nunca usa. O NitroTray nasceu para resolver isso com o básico bem feito — **temperaturas, perfis, ventoinhas, bateria e a tecla Nitro**, tudo em uma janela pequena e um ícone na bandeja, sem instalar driver nenhum.

> **Projeto de vibe-coding, assumido e testado.** O NitroTray foi escrito em parceria com IA, em conversas e iterações, e cada versão publicada é compilada e testada no notebook de referência antes de virar release. O código é aberto: dá para ler, compilar e ajustar o que quiser.

**[⬇ Baixar o instalador](https://github.com/umcarlinho/NitroTray/releases/latest)** · [Relatar um problema ou modelo testado](https://github.com/umcarlinho/NitroTray/issues)

## Por que usar o NitroTray

- **Leve por dentro.** Não instala driver, não cria serviço próprio e não mantém nada além do app e de um auxiliar minúsculo para a tecla Nitro. O que não é necessário simplesmente não está lá.
- **Vive na bandeja.** Inicia já minimizado, com o painel a um clique. Fechar a janela não encerra o programa.
- **Ajustes rápidos, sem o software oficial.** Troque o perfil térmico, force a ventoinha no máximo ou fixe uma rotação manual sem abrir o NitroSense.
- **A tecla Nitro é sua.** Se quiser, o instalador configura a tecla Nitro para abrir o NitroTray no lugar do software da Acer. Se preferir o NitroSense, é só desmarcar a opção.
- **Em português, sem rodeios.** Interface pt-BR, leituras em tempo real e controles com os limites que o firmware do notebook realmente aceita.
- **Sem telemetria, sem conta, sem número de série.** Não há login, coleta de dados nem vínculo com uma unidade específica.

## Funciona no meu notebook?

**O modelo de referência e único testado é o Acer Nitro V 15 ANV15-51** (Core i7-13620H, BIOS V1.60). O aplicativo não é preso a um número de série nem a uma conta; em outro ANV15-51 ele deve se comportar da mesma forma, embora BIOS e configuração de hardware diferentes possam mudar o que o firmware expõe.

**Em outros Acer Nitro ou Predator a compatibilidade não foi confirmada.** O NitroTray conversa com o firmware pela interface ACPI `AcerGamingFunction`, sem driver próprio. Ele consulta os modos e sensores anunciados pelo firmware, mas usa identificadores específicos para as ventoinhas da CPU e da GPU. Encontrar a mesma interface em outro modelo não garante que as leituras e os controles correspondam ao hardware — o limite de bateria, a alimentação USB e a tecla Nitro também variam por modelo.

Para conferir o seu, abra **Informações do Sistema** (`msinfo32`). Se testar em outro equipamento, [conte o resultado](https://github.com/umcarlinho/NitroTray/issues/new) informando **modelo, versão da BIOS e quais recursos funcionaram ou falharam**. Não é preciso informar o número de série.

## O que você controla

| Recurso | Como funciona no ANV15-51 testado |
| --- | --- |
| Temperaturas e rotação | Temperatura da CPU, da GPU e do chassi, com a rotação de cada ventoinha em RPM. Com a GPU dedicada inativa, a leitura aparece como `—`. |
| Perfil térmico | **Silencioso**, **Equilibrado**, **Desempenho** e **Eco**. Este firmware não oferece o modo Turbo. |
| Ventoinhas | **Automático** deixa o firmware cuidar da rotação; **Máximo** força a velocidade máxima; **Manual** permite ajustar CPU e GPU separadamente, de **30% a 100%**. |
| Bateria | Limita a carga a **80%** para preservar a vida útil. Desative para carregar até 100%. |
| USB com o notebook desligado | Alimenta dispositivos pela porta USB compatível, com corte em **10%, 20% ou 30%** de bateria restante. |
| Tecla Nitro | Abre o NitroTray ou traz a janela existente para frente — sem pop-ups e sem erro. |

O projeto não tem controle de RGB, curvas personalizadas de ventoinha nem perfis por jogo. É o NitroSense reduzido ao que importa no dia a dia.

## Instalação e primeiro uso

1. Em [Releases](https://github.com/umcarlinho/NitroTray/releases/latest), baixe **`NitroTray-<versão>-win-x64.msi`**. O pacote para Windows 10/11 x64 já inclui o runtime .NET — não é preciso instalar nada antes.
2. Execute o instalador. Na tela de escolha de recursos, ele **pergunta se você quer usar o NitroTray no botão Nitro** em vez do software oficial da Acer:
   - **Marcado (padrão):** instala o auxiliar `NitroKey.exe` e a tecla passa a abrir o NitroTray.
   - **Desmarcado:** só o painel é instalado e a tecla continua com o software oficial.
3. Abra **NitroTray** pelo menu Iniciar (ou aceite o início automático). O Windows pede permissão de administrador porque o acesso ao firmware exige elevação; daí em diante o app inicia **direto na bandeja**, sem abrir a janela. Clique duas vezes no ícone para abrir o painel, use o botão direito para os controles ou escolha **Sair** para encerrar.

O auxiliar da tecla Nitro só entra em ação no **próximo login**. Para testar logo depois de instalar, abra `NitroKey.exe` uma vez em `C:\Program Files\NitroTray`. Se o NitroTray já estiver aberto ou na bandeja, a tecla apenas traz a janela de volta; se estiver fechado, ela inicia o aplicativo.

Se você mantiver o NitroSense instalado, use apenas um dos dois para aplicar ajustes por vez, para não disputar o controle do firmware. Para desinstalar o NitroTray, procure **NitroTray** em **Configurações → Aplicativos**.

## Imagens

Um vislumbre do painel, dos controles de ventoinha e do ícone na bandeja:

<img width="526" height="709" alt="Painel principal do NitroTray" src="https://github.com/user-attachments/assets/f51a76d3-aeec-4df0-af08-4084e92d8c8f" />
<img width="201" height="152" alt="Controles rápidos na bandeja" src="https://github.com/user-attachments/assets/1a8f21f0-280b-476d-a7b1-589799b87910" />
<img width="380" height="200" alt="Ajuste manual das ventoinhas" src="https://github.com/user-attachments/assets/96ba3a6b-4ae1-4733-b714-0c89c1ff2a4f" />
<img width="473" height="236" alt="Opções de bateria e USB" src="https://github.com/user-attachments/assets/7cfcd8d0-c843-4450-acd6-137f61317402" />
<img width="349" height="174" alt="Perfis térmicos" src="https://github.com/user-attachments/assets/51d824f8-2761-4b5f-8e67-7e461ad4b483" />

## Integridade do download

O MSI não tem assinatura digital de editor. Cada release publica um arquivo `.sha256` ao lado do instalador. Para conferir no PowerShell:

```powershell
Get-FileHash .\NitroTray-1.2.0-win-x64.msi -Algorithm SHA256
```

Compare o resultado com o conteúdo do `.sha256` da mesma release. Se você usa o Windows 11 com Smart App Control ou política de bloqueio de executáveis não assinados, pode ser necessário liberar o arquivo manualmente.

## Como o NitroTray fala com o notebook

Nada de driver ou serviço privilegiado. O app chama as interfaces WMI ACPI que o próprio firmware da Acer expõe (`AcerGamingFunction`, `BatteryControl` e `APGeAction`), sempre elevado via UAC. As chamadas são serializadas e cada ajuste é relido do firmware para confirmar que foi aplicado — se o notebook recusar, o painel mostra o erro em vez de fingir que deu certo.

Em caso de falha de acesso, confirme que a elevação foi autorizada. Se a mensagem persistir, abra uma issue com o **modelo** e a **versão da BIOS**. O log de inicialização fica em `%LOCALAPPDATA%\NitroTray\startup.log` e o da tecla Nitro em `%LOCALAPPDATA%\NitroTray\nitrokey.log`.

## Compilando e contribuindo

Requisitos: Windows 10/11 x64 e SDK .NET 10.

```powershell
dotnet build NitroTray.slnx -c Release
```

- [`src/NitroTray`](src/NitroTray/) — interface WPF e ícone da bandeja.
- [`src/NitroTray.Core`](src/NitroTray.Core/) — camada de acesso ao firmware (WMI ACPI).
- [`tools/NitroKey`](tools/NitroKey/) — auxiliar da tecla Nitro, em executável separado.
- [`installer`](installer/) — projeto WiX que gera o MSI em português.

Para gerar o mesmo instalador distribuído nas releases:

```powershell
.\scripts\build-installer.ps1 -Version 1.2.0
```

O MSI e o checksum ficam em `artifacts/`. O workflow `.github/workflows/release.yml` compila e publica um rascunho de release automaticamente quando uma tag `v*` é enviada.
