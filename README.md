# KorvaneZAP

WhatsApp leve para Windows, da Korvane.

## Baixar
Vá em [Releases](../../releases/latest), baixe o `.zip`, extraia num lugar fixo (ex.: `C:\Programas\KorvaneZAP`) e abra o `KorvaneZAP.exe`.

Na primeira vez o Windows pode mostrar "O Windows protegeu o computador" (o app ainda não é assinado). Clique em **Mais informações** > **Executar assim mesmo**.

Depois leia o QR code com o celular (WhatsApp > Dispositivos conectados), igual ao WhatsApp Web.

## Atalhos
- `Ctrl+Alt+W`: mostrar/esconder de qualquer lugar do Windows
- `Ctrl` + roda do mouse: zoom
- Clique no ícone da bandeja: mostrar/esconder. Botão direito: menu.

## Desempenho (bandeja > Desempenho)
- Economizar memória quando minimizado (ligado por padrão).
- Reduzir animações (ligado por padrão): menos CPU.
- "Uso de memória" no menu mostra quanto o app gasta agora.
- "Sair" fecha de verdade; o X manda para a bandeja (dá para mudar em Opções).

## Onde ficam os dados
Tudo fica na pasta `dados`, ao lado do `KorvaneZAP.exe`:
- `dados\config.json`: configurações
- `dados\WebView2`: sessão do WhatsApp (apague com o app fechado para deslogar de vez)

Não compartilhe a pasta `dados`: ela mantém o seu WhatsApp conectado.

## Atualizar
Feche pela bandeja > **Sair** e troque só o `KorvaneZAP.exe`, mantendo a pasta `dados`. Quem vem da 1.0.0 precisa ler o QR code de novo, porque os dados mudaram de lugar.

Requer Windows 10/11 com o Microsoft Edge WebView2 Runtime (já vem no Windows 11).

## Código
O código-fonte está em `src/` (C#, .NET 8, WinForms + WebView2).

O KorvaneZAP não é afiliado ao WhatsApp nem à Meta.
