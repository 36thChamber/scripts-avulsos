# Prisma · Triagem de itens do Path of Exile 2

O Prisma é um aplicativo portátil para Windows. Ao copiar um item, você recebe uma indicação de **Trade**, **Salvage**, **NPC** ou **Revisar**, acompanhada dos motivos. A análise é local e funciona em português e inglês. Os critérios seguem o [guia de loot](../mirror/loot.md) e servem para selecionar o que merece uma pesquisa de preço. O aplicativo não vende, recicla nem altera itens.

![Prisma com um exemplo fictício de botas mágicas para consultar no Trade](prisma.png)

## Como usar

1. Abra `Prisma.exe`. Para testar sem o jogo, alterne entre **Botas**, **Peitoral**, **Luvas** e **Anel**. Clique em **Testar aviso** para ver como a sugestão aparece durante a partida.
2. Ative **Triagem no jogo**. Deixe o Prisma aberto, mesmo minimizado. Use o PoE 2 em janela ou janela sem bordas.
3. Com o cursor sobre um item no inventário, pressione **Ctrl+C**. O aviso aparece por cinco segundos no canto superior esquerdo, sem tomar o foco ou interceptar cliques. Solte C antes da próxima cópia.
4. Na janela principal, selecione uma peça no **Histórico** para rever a decisão. **Ver texto** exibe a cópia original. **Limpar** remove as peças da sessão.
5. Em **Ajustes**, altere a duração e o canto do aviso, a liga do Trade e a opção **Priorizar ouro**. Esta opção recalcula também o histórico. Quando a alternativa for reciclar uma peça fraca, o aplicativo passa a sugerir NPC. A configuração inicial usa Conquerors of Wraeclast. As preferências duram até fechar a janela.

**Modo manual.** Copie o item no jogo, volte ao Prisma e pressione **Ctrl+V** ou clique em **Colar item**. Esse modo funciona mesmo com a triagem no jogo desligada. A análise aceita uma peça por vez.

**Se o aviso não aparecer**, confira se a triagem está ativa, se os painéis de texto e ajustes estão fechados e se o jogo tem o foco. Uma cópia muito rápida pode chegar ao Windows depois que as teclas já foram soltas. Também pode haver disputa pela área de transferência com outro programa ou limitação do modo de tela cheia. Nesse caso, confira o nome da peça com Ctrl+V no Prisma. O aviso anterior pode se referir a outro item.

## Como interpretar

| Indicação | Critério | Exemplo de ação |
| --- | --- | --- |
| **Trade** | Um sinal forte ou dois sinais úteis, um único identificado sem alertas, uma base excepcional ou uma moeda negociável | Compare peças semelhantes. Botas mágicas com 30% de movimento e 35% de resistência a fogo merecem pesquisa antes de gastar uma essência. |
| **Salvage** | Peça sem alerta de valor com qualidade comum ou encaixes em uma família reconhecida | Um peitoral com 10% de qualidade e dois encaixes vazios pode render dois Armourer’s Scraps e dois Artificer’s Shards. Confira a prévia da bancada. |
| **NPC** | Equipamento fraco sem retorno de Salvage identificado ou com prioridade para ouro | Venda se não for uma melhoria. Para mágicos ou raros, compare também o desencanto se precisar de fragmentos. |
| **Revisar** | Falta de dados, item sem identificação, runa inserida, corrupção, fratura, qualidade alternativa, classe desconhecida ou valor incerto | Separe a peça e examine o texto original. Uma cópia inválida retira a sugestão anterior da tela e fica fora do histórico. |

Alguns critérios em [Motor.cs](Motor.cs) são deliberadamente conservadores.

- Exemplos de sinais moderados incluem 25% de movimento nas botas, +70 de vida, 25% de resistência a um elemento ou 15% de resistência a caos. Um sinal isolado já protege a peça de uma recomendação de descarte.
- Entre os sinais fortes estão 35% de movimento, +2 em níveis de habilidades e +35 de Espírito em peitoral ou acessório. Para armas marciais, o motor soma as médias dos danos exibidos e multiplica pelos ataques por segundo. Os pisos de pesquisa direta são 300 DPS para armas de uma mão e 500 para as de duas mãos.
- Bases normais e mágicas a partir do nível de item 75 ficam protegidas. A partir de 82, a recomendação tende a ser Trade. Os limites são ajustáveis no código e não representam preços ou garantias de venda.
- A leitura reconhece alguns modificadores avançados e intervalos de rolagem. Uma linha desconhecida impede indicar NPC ou Salvage. Acessórios sem sinais suficientes vão para revisão. O Prisma não conhece seu personagem, o inventário, as necessidades da sua build ou os preços atuais.
- A estimativa soma um fragmento de Artífice por encaixe e uma unidade do material correspondente a cada 5% de qualidade normal. Uma sobra pode render outra unidade. **Reciclar destrói a peça e pode destruir os encaixáveis.** Confira a prévia antes de confirmar qualquer ação.

## Consulta de preços

**Comparar no Trade** abre o site oficial no navegador, com filtros parciais gerados por [Trade.cs](Trade.cs). Confirme a liga, os filtros, a corrupção, a qualidade, a base e o nível do item. O site pode pedir login. O Prisma não consulta anúncios em segundo plano nem calcula um preço de venda.

- Para únicos identificados e bases normais, a consulta por nome exige a cópia do jogo em inglês.
- Para botas, luvas, elmos, peitorais, cintos, anéis e amuletos mágicos ou raros, a busca considera a classe, a raridade e até três modificadores explícitos reconhecidos. Usa o movimento integral e 90% dos outros valores selecionados, arredondados para baixo. Entre os filtros estão vida, Espírito, resistências e atributos.
- Quando faltam filtros compatíveis, o botão passa a dizer **Abrir Trade da liga**. Para buscar pela própria peça dentro do jogo, experimente **Shift + Alt + clique**. O formato dos links externos pode mudar e a interpretação dos filtros pelo site não foi validada ao vivo.

## Privacidade e funcionamento

A triagem no jogo começa desativada. Ao ativá-la, [Windows.cs](Windows.cs) recebe notificações de cópia do Windows. A leitura automática exige o PoE 2 em primeiro plano, uma sequência nova de cópia e Ctrl+C pressionado. Se o Windows informar outra aplicação como dona da cópia, o evento é descartado. Cada comando lê o texto uma única vez. Não há captura de tela, envio de teclas, acesso à memória ou aos arquivos do jogo. O aplicativo não precisa de senha, cookie ou chave de API.

O histórico contém até 30 cópias reconhecidas em memória. A repetição imediata da mesma peça atualiza sua entrada. Nenhum arquivo de histórico é salvo. A área de transferência do próprio Windows permanece inalterada pelo Prisma. Só o botão do Trade abre o navegador, com a liga e os critérios aplicáveis. O link não inclui a cópia completa nem notas do item.

## Compilar e testar

Requer Windows 10 ou 11 de 64 bits com .NET Framework 4.8, WPF e PowerShell. O [script de compilação](compilar.ps1) usa o compilador C# que acompanha o Framework, sem NuGet ou SDK adicional. Execute a partir da raiz deste repositório.

```powershell
.\poe\triagem\compilar.ps1 -Testar
.\poe\triagem\bin\Prisma.exe
```

O script gera `bin\Prisma.exe` com [a janela principal](Prisma.xaml) e [o aviso](Aviso.xaml) embutidos. Apenas esse executável é necessário para uso local. Os binários são gerados localmente e ficam fora do Git. Feche o executável da pasta de saída antes de recompilar.

- Sem parâmetros, o script compila apenas o aplicativo.
- `-Testar` também compila e executa `bin\PrismaTests.exe`. [MotorTests.cs](MotorTests.cs) valida exemplos sintéticos e proteção de itens. [TradeTests.cs](TradeTests.cs) decodifica as consultas sem acesso à rede. [Testes.cs](Testes.cs) verifica a repetição de cópias, a interface, os avisos, os ajustes e o histórico. Os testes não leem a área de transferência e não simulam teclas no cliente.
- `-Previas` executa os testes e desenha as janelas em PNG na pasta `bin` com dados fictícios. A imagem deste guia vem de `bin\Trade.png`. O teste também recria `bin\Prisma.ico` a partir da marca vetorial da janela. Para atualizar o ícone do executável, copie esse arquivo para a pasta do script e compile novamente. A integração de Ctrl+C com o cliente real precisa ser conferida em jogo.

## Referências

A implementação independente segue os [critérios de triagem do projeto](../mirror/loot.md), o [gerador de links do Trade](../trade2/README.md) e a [política da GGG para ferramentas de terceiros](https://www.pathofexile.com/developer/docs#policy). O formato da cópia foi conferido em [exemplos de equipamentos em inglês](https://github.com/S-Borkowski/ExilePact2/blob/main/docs/RUNTIME_DATA_MODELS.md#item-text-ctrlaltc-and-ctrlc) e [um relato em português](https://github.com/Kvan7/Exiled-Exchange-2/issues/1123). Os identificadores de filtros foram verificados nos dados de [modificadores do Exiled Exchange 2](https://github.com/Kvan7/Exiled-Exchange-2/blob/master/renderer/public/data/en/stats.ndjson). Consulte também a [bancada de Salvage](https://www.poe2wiki.net/wiki/Salvage_Bench) e as [mudanças na busca por item e nos catalisadores](https://poe2db.tw/us/Version_0.5.0).

Path of Exile é da Grinding Gear Games. O Prisma não tem vínculo com a empresa nem seu endosso.
