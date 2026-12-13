# NitroTray

NitroTray é um aplicativo independente para Windows que permite acompanhar as temperaturas e ajustar a refrigeração de notebooks Acer compatíveis. Pelo ícone na bandeja, você pode conferir a temperatura da CPU e da GPU, escolher um perfil térmico ou mudar o comportamento das ventoinhas sem abrir o NitroSense.

**[Baixar o instalador para Windows x64](https://github.com/umcarlinho/NitroTray/releases/latest)** · [Relatar um problema ou modelo testado](https://github.com/umcarlinho/NitroTray/issues)

## Funciona no meu notebook?

**O modelo testado é o Acer Nitro V 15 ANV15-51** (Core i7-13620H, BIOS V1.60). O programa não está vinculado a uma unidade específica, a um número de série ou a uma conta. Se você tem outro ANV15-51, esse é o modelo de referência; configurações de hardware e versões de BIOS diferentes ainda podem afetar os recursos disponíveis.

**Em outros Acer Nitro ou Predator, a compatibilidade não foi confirmada.** O NitroTray se comunica diretamente com o firmware pela interface `AcerGamingFunction`, sem instalar driver próprio. Ele consulta os modos e sensores anunciados pelo firmware, mas usa identificadores específicos para as ventoinhas da CPU e da GPU. Por isso, encontrar a mesma interface em outro modelo não garante que as leituras ou os controles correspondam ao hardware. O limite de bateria, a alimentação USB e a tecla Nitro também dependem do modelo.

Para descobrir o modelo exato e a versão da BIOS, abra **Informações do Sistema** (`msinfo32`) no Windows. Se experimentar o aplicativo em outro equipamento, [conte o resultado](https://github.com/umcarlinho/NitroTray/issues/new): informe **modelo, BIOS e quais recursos funcionaram ou falharam**. Não é necessário informar o número de série.

## O que você pode controlar

| Recurso | Como funciona no ANV15-51 testado |
| --- | --- |
| Temperaturas e rotação | Mostra as temperaturas da CPU, da GPU e do chassi, além da rotação de cada ventoinha em RPM. Quando a GPU dedicada está inativa, a temperatura aparece como `—`. |
| Perfil térmico | Permite escolher entre **Silencioso**, **Equilibrado**, **Desempenho** e **Eco**. Esse firmware não oferece o modo Turbo. |
| Ventoinhas | Em **Automático**, o firmware controla a rotação. **Máximo** força a velocidade máxima. Em **Manual**, você ajusta CPU e GPU separadamente, de 30% a 100%. |
| Bateria | A opção de otimização limita a carga do notebook a **80%**. Desative-a quando quiser carregar até 100%. |
| USB com o notebook desligado | Permite alimentar um dispositivo pela porta USB compatível. Escolha **10%, 20% ou 30%** de bateria restante como ponto de corte para interromper a alimentação. |
| Tecla Nitro | Abre o NitroTray ou traz a janela existente para frente. |

O projeto não oferece controle de RGB, curvas personalizadas de ventoinha nem perfis por jogo.

## Instalação e primeiro uso

1. Em [Releases](https://github.com/umcarlinho/NitroTray/releases/latest), baixe o arquivo **`NitroTray-<versão>-win-x64.msi`**. O pacote para Windows 10/11 x64 já inclui o runtime .NET.
2. Execute o instalador e abra **NitroTray** pelo menu Iniciar. O Windows pede permissão de administrador porque o acesso aos controles do firmware exige elevação. Não é necessário desinstalar o NitroSense; se mantiver os dois, use apenas um deles para aplicar ajustes por vez.
3. Depois de instalado, o NitroTray e o auxiliar da tecla Nitro passam a iniciar com o Windows: o painel abre **direto na bandeja**, sem exibir a janela. Feche a janela a qualquer momento para voltar à bandeja. Clique duas vezes no ícone para abrir o painel ou use o botão direito para acessar os controles. Para encerrar, escolha **Sair**.

O auxiliar da tecla Nitro (`NitroKey.exe`) começa a funcionar no próximo login. Para usar a tecla logo após a instalação, abra o auxiliar uma vez na pasta `NitroTray` em **Arquivos de Programas**. Se o NitroTray já estiver na bandeja, a tecla apenas traz a janela de volta; se estiver encerrado, ela abre o aplicativo.

O MSI não tem assinatura digital de editor. Cada release inclui um arquivo `.sha256` para conferir o download. Para desinstalar, procure **NitroTray** em **Configurações → Aplicativos**.

## Imagens
<img width="526" height="709" alt="image" src="https://github.com/user-attachments/assets/f51a76d3-aeec-4df0-af08-4084e92d8c8f" />
<img width="201" height="152" alt="image" src="https://github.com/user-attachments/assets/1a8f21f0-280b-476d-a7b1-589799b87910" />
<img width="380" height="200" alt="image" src="https://github.com/user-attachments/assets/96ba3a6b-4ae1-4733-b714-0c89c1ff2a4f" />
<img width="473" height="236" alt="image" src="https://github.com/user-attachments/assets/7cfcd8d0-c843-4450-acd6-137f61317402" />
<img width="349" height="174" alt="image" src="https://github.com/user-attachments/assets/51d824f8-2761-4b5f-8e67-7e461ad4b483" />

## Suporte e desenvolvimento

Se o painel informar que não conseguiu acessar `AcerGamingFunction`, confirme que a execução como administrador foi autorizada. Se a mensagem persistir, inclua o modelo e a versão da BIOS no relato. O registro da inicialização fica em `%LOCALAPPDATA%\NitroTray\startup.log`.

Para compilar no Windows com o SDK .NET 10:

```powershell
dotnet build NitroTray.slnx -c Release
```

A [interface WPF](src/NitroTray/) e a [camada de acesso ao firmware](src/NitroTray.Core/) ficam em `src/`. O [auxiliar da tecla Nitro](tools/NitroKey/) é um executável separado. Para gerar o mesmo formato de instalador distribuído nas releases, execute `.\scripts\build-installer.ps1` na raiz do repositório; o MSI e seu checksum ficam em `artifacts/`.
