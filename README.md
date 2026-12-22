# KorvaneZAP

WhatsApp leve para Windows, da Korvane.

## Baixar
Vá em [Releases](../../releases/latest), baixe e abra o `KorvaneZAP-Setup.exe`. Ele instala só para você, sem pedir administrador.

Na primeira vez o Windows pode mostrar "O Windows protegeu o computador" (o app ainda não é assinado). Clique em **Mais informações** > **Executar assim mesmo**.

Depois leia o QR code com o celular (WhatsApp > Dispositivos conectados), igual ao WhatsApp Web.

## Atalhos
- `Ctrl` + roda do mouse: zoom
- Clique no ícone da bandeja: mostrar/esconder. Botão direito: menu.

## Desempenho (bandeja > Desempenho)
- Economizar memória quando minimizado (ligado por padrão).
- Reduzir animações (ligado por padrão): menos CPU.
- "Uso de memória" no menu mostra quanto o app gasta agora.
- "Sair" fecha de verdade; o X manda para a bandeja (dá para mudar em Opções).

## Onde ficam os dados
Tudo fica em `%LOCALAPPDATA%\KorvaneZAP\dados`:
- `dados\config.json`: configurações
- `dados\WebView2`: sessão do WhatsApp (apague com o app fechado para deslogar de vez)

Não compartilhe a pasta `dados`: ela mantém o seu WhatsApp conectado.

## Atualizar
Abra o instalador da versão nova: ele fecha o app e mantém o login.

**Vindo do ZIP (1.3.1):** feche o app pela bandeja > **Sair**, baixe o `KorvaneZAP.zip`, troque o `KorvaneZAP.exe` da sua pasta pelo novo e abra uma vez, para o login ir para o lugar novo. Depois feche, instale normalmente e apague a pasta do ZIP.

Quem vem da 1.0.0 precisa ler o QR code de novo.

Requer Windows 10/11 com o Microsoft Edge WebView2 Runtime (já vem no Windows 11).

## Privacidade
O KorvaneZAP abre o WhatsApp Web oficial (web.whatsapp.com) numa janela própria. A Korvane não tem servidor para ele e não recebe mensagens, contatos, estatísticas nem qualquer outro dado. O login e as configurações ficam só no seu computador. As conversas passam pelo WhatsApp, sob a política de privacidade dele, e a janela usa o Microsoft Edge WebView2, da Microsoft, com a proteção SmartScreen ligada.

Contato: contato@korvane.com.br

## Código
A pasta `src/` tem o código da versão 1.3.1 (C#, .NET 8, WinForms + WebView2).

O KorvaneZAP não é afiliado ao WhatsApp nem à Meta.
