# WebSdrCatSync — requisitos atuais

Este documento descreve o comportamento aceito do aplicativo. O README é a referência de uso público; este arquivo preserva as decisões funcionais do projeto.

## Navegador e WebSDR

- Abrir páginas HTTP/HTTPS em WebView2 Evergreen sem desativar proteções do navegador.
- Preservar a interface e todos os controles nativos do receptor WebSDR.
- Não criar Click + Tune próprio, não interpretar coordenadas de mouse e não duplicar controles de frequência, modo, banda ou filtro.
- Iniciar automaticamente o monitor de estado após cada navegação.
- Continuar funcionando como navegador quando a API do receptor não for reconhecida.
- Usar o estado efetivo de frequência e modo, nunca texto de tela ou coordenadas, como fonte de sincronismo.

## Rádio e OmniRig

- Usar exclusivamente o servidor COM OmniRig para CAT; nunca abrir a porta serial diretamente.
- Permitir seleção entre RIG1 e RIG2 e abrir Settings somente por ação explícita do operador.
- Ler frequência RX, frequência TX quando disponível, modo, conexão e TX/RX.
- Sincronizar somente frequência e os modos LSB, USB, AM, CW e FM.
- Operar em simplex no escopo atual. Split, TX VFO, RIT, XIT, offset CW e largura de banda não são sincronizados.
- Não enviar PTT, transmissão, CAT bruto ou qualquer comando de TX.

## Sincronismo

- Com **Sync** marcado, sincronizar frequência e modo entre rádio e WebSDR quando ambos os lados expuserem dados compatíveis.
- Ao iniciar uma sessão Sync, aplicar primeiro o estado atual do rádio ao WebSDR e ignorar as mudanças transitórias do WebSDR até essa operação terminar; elas não podem alterar o rádio.
- Comparar o estado confirmado antes de escrever e suprimir eco/loop da própria alteração.
- Coalescer mudanças rápidas para preservar apenas o estado efetivo mais recente.
- Com Sync desmarcado, manter leitura CAT e navegação WebSDR, mas sem alterar o outro lado.
- Sync permanece disponível e preserva a preferência salva em páginas comuns ou incompatíveis; a sessão apenas fica inativa até haver dados compatíveis.

## Áudio e preferências

- **Mute on TX** é opcional, permanece disponível e só silencia o áudio incorporado após leitura TX confirmada pelo OmniRig.
- Persistir em `%LOCALAPPDATA%\WebSdrCatSync\settings.json`: favoritos, último endereço, zoom, Rig selecionado, Sync, Mute on TX e geometria da janela.
- Permitir incluir, remover e reordenar favoritos HTTP/HTTPS pelo painel **Controle Web SDR**, sem inserir um favorito fixo.
- Não persistir credenciais, cookies, parâmetros de porta serial, modelo de rádio ou configuração OmniRig.
- Localizar o painel central pela `CultureInfo.CurrentUICulture`: português em `pt-*`; inglês para os demais idiomas. Termos CAT permanecem em inglês.

## Segurança

- Páginas remotas são não confiáveis e nunca recebem objetos COM, acesso a arquivos ou comandos nativos.
- Scripts são definidos pela aplicação e vinculados ao documento/navegação ativos.
- Falhas de navegador, página ou CAT não devem encerrar a aplicação nem provocar transmissão.

## Distribuição

- O instalador Inno Setup e o pacote `win-x86` autocontido são publicados como
  assets de GitHub Releases, nunca como artefatos gerados versionados no repositório.
- A pasta `Release/` deve apontar de forma visível para a versão publicada e
  para as instruções de instalação.
