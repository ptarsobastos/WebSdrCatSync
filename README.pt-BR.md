# WebSdrCatSync

O WebSdrCatSync é uma aplicação Windows para sincronizar um transceptor local e um receptor WebSDR remoto por meio do OmniRig e de um navegador WebView2 incorporado.

A aplicação preserva a interface nativa do receptor. Sintonia, modo, bandas, filtros, waterfall, controles de áudio e demais recursos continuam pertencendo à página do WebSDR.

English documentation: [README.md](README.md).

## Estado atual

A `0.3.0` foi validada manualmente pelo mantenedor com:

- WebSDR Pardinho;
- receptores WebSDR clássicos, incluindo Northern Utah WebSDR;
- Yaesu FT-891 por OmniRig;
- sincronismo bidirecional de frequência e modo para LSB, USB, AM, CW e FM;
- silenciamento opcional do áudio do navegador durante TX;
- escala de exibição Windows em 100% e 125%.

A disponibilidade do K1RA depende do serviço público do receptor e não é obrigatória para o baseline atual.

A versão `0.3.2` impede que estados transitórios do WebSDR durante a inicialização do Sync alterem o rádio. A validação manual da interface desta atualização de manutenção está pendente.

## Recursos

- Navegador HTTP/HTTPS incorporado, baseado no Microsoft Edge WebView2 Evergreen.
- Interação nativa com WebSDR, sem Click + Tune criado pelo aplicativo.
- Monitoramento automático do estado do WebSDR após cada navegação.
- Seleção de Rig1/Rig2 do OmniRig e acesso ao diálogo oficial de Settings.
- Sincronismo bidirecional de frequência e modo com **Sync** habilitado.
- Modos inicialmente suportados: LSB, USB, AM, CW e FM.
- **Mute on TX** opcional, que silencia somente o áudio do navegador após o OmniRig confirmar TX.
- Preferências locais persistentes: favoritos, último endereço, zoom, Rig, Sync, Mute on TX e geometria da janela.
- Editor de favoritos: incluir endereços HTTP/HTTPS, remover itens e reordenar o menu. Nenhum favorito fixo é incluído.
- Painel central localizado por `CultureInfo.CurrentUICulture`: português em `pt-*` e inglês nos demais idiomas. A terminologia CAT permanece em inglês.

## Limites de segurança

- O WebSdrCatSync nunca envia PTT ou comandos de transmissão.
- Não abre a porta serial diretamente; OmniRig é o único caminho CAT.
- Split, TX VFO, RIT, XIT, sincronismo de largura de banda e comandos CAT brutos estão fora do escopo atual.
- A página não recebe acesso nativo/COM. Os scripts do navegador são fixos na aplicação e atuam somente no documento ativo.

## Requisitos

- Windows 10 ou Windows 11.
- Microsoft Edge WebView2 Evergreen Runtime.
- OmniRig configurado pelo operador, apenas quando for necessário sincronizar CAT.
- Rádio suportado pelo driver OmniRig instalado.

O alvo atual de distribuição é `win-x86` autocontido, compatível com o registro OmniRig validado no ambiente do FT-891.

## Uso básico

1. Configure o rádio no OmniRig e selecione **RIG1** ou **RIG2** no WebSdrCatSync.
2. Abra um endereço WebSDR no painel central.
3. Aguarde o estado do rádio ficar **On-line**.
4. Habilite **Sync** para sincronizar mudanças suportadas de frequência e modo nos dois sentidos.
5. Habilite **Mute on TX** se desejar evitar microfonia no alto-falante durante a transmissão.

Ao iniciar o Sync, a frequência e o modo atuais do rádio definem o estado inicial do WebSDR. Mudanças detectadas no WebSDR enquanto a página ainda se estabiliza não são escritas de volta no rádio.

Com Sync desmarcado, rádio e WebSDR permanecem independentes, enquanto as leituras CAT continuam sendo atualizadas.

## Dados locais

As preferências ficam em `%LOCALAPPDATA%\WebSdrCatSync\settings.json`.
O aplicativo não armazena porta serial, modelo do rádio ou parâmetros CAT do OmniRig. Logs de diagnóstico, quando gerados, ficam em `%LOCALAPPDATA%\WebSdrCatSync\diagnostics`.

## Compilação

Requer o SDK .NET 10:

```powershell
dotnet build WebSdrCatSync.csproj --configuration Release -p:Platform=x86
dotnet publish WebSdrCatSync.csproj --configuration Release --runtime win-x86 --self-contained true -p:Platform=x86
```

## Licença

Licenciado sob a [Licença MIT](LICENSE).
