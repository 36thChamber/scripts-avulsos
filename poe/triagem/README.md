# Prisma · Triagem de itens do Path of Exile 2

O Prisma é um aplicativo portátil para Windows. A versão 0.5 considera os prefixos e sufixos livres de equipamentos de **nível do item 83 ou superior** antes de indicar Salvage ou NPC. O piso inicial de Trade é **50 ex**. A análise da cópia acontece no computador e funciona em português e inglês. Os critérios locais seguem o [guia de loot](../mirror/loot.md). O aplicativo não vende, recicla nem altera itens.

![Prisma com a mediana de anúncios para um exemplo fictício de botas raras](prisma.png)

## Como usar

1. Abra `Prisma.exe`. A cotação começa ligada. Para testar sem o jogo, alterne entre **Botas**, **Peitoral**, **Luvas**, **Anel**, **Moeda**, **Único** e **Craft**. Clique em **Testar aviso** para ver a recomendação e o preço sobre as outras janelas.
2. Ative **Triagem no jogo**. Deixe o Prisma aberto, mesmo minimizado. Use o PoE 2 em janela ou janela sem bordas.
3. Com o cursor sobre um item no inventário, pressione **Ctrl+C**. O aviso aparece por cinco segundos no canto superior esquerdo, sem tomar o foco ou interceptar cliques. Solte C antes da próxima cópia.
4. Na janela principal, selecione uma peça no **Histórico** para rever a decisão. **Ver texto** exibe a cópia original. **Limpar** remove as peças da sessão.
5. Em **Ajustes**, escolha a liga do Trade e das cotações, altere o aviso ou desligue **Cotação automática**. A opção **Priorizar ouro** indica NPC quando o Prisma normalmente sugeriria Salvage. A configuração inicial usa Conquerors of Wraeclast. Os ajustes desse painel duram até fechar a janela.

**Modo manual.** Copie o item no jogo, volte ao Prisma e pressione **Ctrl+V** ou clique em **Colar item**. Esse modo funciona mesmo com a triagem no jogo desligada. A análise aceita uma peça por vez.

**Se o aviso não aparecer**, confira se a triagem está ativa, se os painéis de texto e ajustes estão fechados e se o jogo tem o foco. Uma cópia muito rápida pode chegar ao Windows depois que as teclas já foram soltas. Também pode haver disputa pela área de transferência com outro programa ou limitação do modo de tela cheia. Nesse caso, confira o nome da peça com Ctrl+V no Prisma. O aviso anterior pode se referir a outro item.

## Piso de Trade

Escolha o perfil na coluna esquerda. Arraste o controle ou use **−** e **+** para ajustar de **5 a 250 ex**, em passos de 1 ex. Cada perfil guarda o próprio valor. **Restaurar** repõe apenas o piso do perfil selecionado.

| Perfil | Piso inicial |
| --- | ---: |
| Soft | 5 ex |
| **Medium (padrão)** | **50 ex** |
| Strict | 100 ex |
| Uber Strict | 250 ex |

No Medium inicial, uma cotação confiável de **50 ex** já vale Trade. A **49,99 ex**, botas de nível 81 com um encaixe vazio vão para Salvage e botas sem qualidade nem encaixes vão para o NPC. A partir do nível de item 83, o Prisma verifica primeiro o espaço para craft. O cálculo usa o preço antes do arredondamento. Para moedas, conta o valor da pilha inteira. O retorno dos materiais de Salvage não entra nessa comparação.

A cotação confiável prevalece sobre a avaliação inicial dos atributos, inclusive para um raro que exigiria revisão pela combinação dos modificadores. Se você desligar a cotação, o piso fica pausado e o Prisma usa apenas as características do item.

![As mesmas botas de 111,9 ex no Uber Strict, abaixo do piso de 250 ex e sem material de bancada](abaixo.png)

Mudar de perfil ou ajustar o preço atualiza o aviso, a peça e o histórico com os preços já consultados. Uma consulta em andamento usa o perfil ativo quando a resposta chega. Ao trocar de liga, selecione a peça novamente para buscar o preço da nova liga.

[Perfis.cs](Perfis.cs) salva o perfil ativo e os quatro pisos em `%LOCALAPPDATA%\PrismaPoE2\perfis.json` para o usuário atual do Windows. Se faltar o arquivo ou o conteúdo for inválido, o Prisma começa em Medium com os valores iniciais. **Perfil não salvo** indica que a mudança ainda vale na sessão, mas houve falha de gravação.

## Potencial de craft

Escolha o exemplo **Craft** e troque de Medium para Uber Strict. Na amostra abaixo, as botas de nível 83 têm um prefixo e um sufixo livres. A mediana atual de 111,9 ex alcança o piso de 50 ex e a indicação é **Trade**. Com piso de 250 ex, a indicação passa a **Craft** mesmo com um encaixe vazio ou com **Priorizar ouro** ativado.

![Botas de nível 83 protegidas para craft com estimativas separadas de prefixo e sufixo](craft.png)

**O corte usa o nível do item.** Peças de nível 82 ou menor seguem a triagem sem sugestão de craft, independentemente do nível exigido para equipar. A proteção inclui bases normais elegíveis e equipamentos mágicos ou raros com espaço. Não abrange únicos, joias, frascos, patuás, moedas ou classes sem suporte. Cópias com condições especiais, como corrupção, falta de identificação ou runa inserida, continuam em revisão.

- [Afixos.cs](Afixos.cs) conta cada cabeçalho de prefixo ou sufixo uma vez. Um modificador híbrido com duas linhas ocupa uma vaga. Implícitos, habilidades da base, encaixes e requisitos ficam fora da contagem. A capacidade padrão dos equipamentos cobertos é de três prefixos e três sufixos nos raros e um de cada nos mágicos. O Prisma aplica [alterações de capacidade descritas no item](https://poe2db.tw/pt/Changes_to_Allowed_Modifier_Count).
- Com a cópia simples, o Prisma reconhece alguns padrões de vida, mana, movimento, atributos e resistências e marca a contagem como **Estimativa**. Se houver indício de espaço mas o lado for desconhecido, a peça fica protegida sem um número inventado de prefixos ou sufixos. Uma contagem contraditória ou insuficiente para decidir se há vagas impede o descarte. Confira com **Alt** ou experimente **Ctrl+Alt+C** para obter a [cópia com cabeçalhos](https://github.com/S-Borkowski/ExilePact2/blob/main/docs/RUNTIME_DATA_MODELS.md#item-text-ctrlaltc-and-ctrlc).
- **Craft** significa reservar a peça para avaliar o investimento. Uma peça completa com cotação confiável abaixo do piso segue para Salvage ou NPC. Se o preço de um raro for incerto, a indicação é Revisar e a janela ainda mostra as vagas detectadas. Bases normais e mágicas elegíveis podem indicar Craft sem uma cotação de raro.

### Como ler as simulações

Os dados de anúncios não informam as vagas de cada peça. O Prisma mantém a mediana atual e mostra, separadamente, o preço de peças semelhantes com **uma mudança por vez**. Nenhuma projeção altera o valor usado para decidir Trade. Os resultados não incluem custo, probabilidade de conseguir o modificador ou garantia de venda. Uma mediana simulada pode até ser menor, pois o grupo de anúncios muda.

Em botas, luvas, elmos, peitorais, anéis, cintos e amuletos raros compatíveis, [Vizinhos.cs](Vizinhos.cs) testa um prefixo de +100 de vida se estiver ausente. Para botas e luvas que já tenham vida, pode testar +80 de mana. Para um sufixo livre, testa +30% de uma resistência ausente, na ordem fogo, frio e raio. São hipóteses inspiradas nas famílias de modificadores de [botas](https://poe2db.tw/us/Boots_dex) e [luvas](https://poe2db.tw/us/Gloves_dex). Confirme se a base admite a mudança antes de investir.

Cada hipótese exige o lado livre identificado, cotação original confiável e dez anúncios próximos com o atributo na faixa de ±20% do alvo. A tela mostra a mediana e, entre parênteses, a faixa central. Sem amostra suficiente, com alta dispersão ou sem uma hipótese compatível, o Prisma omite a simulação e mantém a proteção da peça. A troca de perfil reutiliza as mesmas comparações locais.

## Como interpretar

| Indicação | Critério | Exemplo de ação |
| --- | --- | --- |
| **Trade** | A estimativa confiável atinge ou supera o piso | Compare ofertas da mesma liga antes de anunciar. |
| **Craft** | Base elegível de nível 83 ou superior, com espaço confirmado ou provável para melhorias | Guarde a peça e confira o custo antes de modificar. |
| **Salvage** | Equipamento abaixo do piso, sem proteção de craft, com qualidade comum positiva ou encaixe vazio e prioridade para materiais | Um peitoral com 10% de qualidade e dois encaixes vazios pode render dois Armourer’s Scraps e dois Artificer’s Shards. Confira a prévia da bancada. |
| **NPC** | Equipamento abaixo do piso, sem proteção de craft, sem retorno de Salvage identificado ou com prioridade para ouro | Venda se não for uma melhoria. Para mágicos ou raros, compare também o desencanto se precisar de fragmentos. |
| **Guardar** | Moedas ou outros bens de troca cotados abaixo do piso, como gemas brutas e runas avulsas | Guarde para uso ou acumule uma pilha maior. |
| **Revisar** | Cotação pendente, indisponível, vencida ou incerta. Itens sem identificação, com runa inserida, corrompidos ou com qualidade alternativa não têm comparação segura | Confira o motivo na tela. Uma cópia inválida retira a sugestão anterior e fica fora do histórico. |

A triagem local em [Motor.cs](Motor.cs) continua atendendo equipamentos comuns sem modelo de revenda. Por exemplo, um peitoral normal com encaixes pode ir para Salvage e luvas fracas da campanha para o NPC. Se um raro elegível para cotação não tiver uma amostra confiável, ele fica em Revisar.

- Exemplos de sinais moderados incluem 25% de movimento nas botas, +70 de vida, 25% de resistência a um elemento ou 15% de resistência a caos. Na triagem local, um sinal isolado já impede sugerir descarte.
- Entre os sinais fortes estão 35% de movimento, +2 em níveis de habilidades e +35 de Espírito em peitoral ou acessório. Para armas marciais, o motor soma as médias dos danos exibidos e multiplica pelos ataques por segundo. Os pisos de pesquisa direta são 300 DPS para armas de uma mão e 500 para as de duas mãos.
- A triagem local pede atenção às bases de nível alto. A recomendação de craft só começa no nível de item 83.
- A leitura reconhece alguns modificadores avançados e intervalos de rolagem. A triagem local pede revisão para acessórios sem sinais suficientes ou linhas desconhecidas. O Prisma não conhece seu personagem, inventário ou as necessidades da sua build.
- A estimativa soma um fragmento de Artífice por encaixe e uma unidade do material correspondente a cada 5% de qualidade normal. Uma sobra pode render outra unidade. **Reciclar destrói a peça e pode destruir os encaixáveis.** Confira a prévia antes de confirmar qualquer ação.

## Cotação automática

A janela e o aviso exibem a estimativa, a fonte e a data. **Ex** significa Exalted Orb e **div** significa Divine Orb. Os valores servem para comparar ofertas. Preços anunciados podem divergir dos preços de venda.

### Raros identificados

[Atributos.cs](Atributos.cs) extrai os modificadores e os totais de defesa ou dano. [Vizinhos.cs](Vizinhos.cs) procura os dez anúncios mais próximos no conjunto da mesma liga e categoria, usando as matrizes publicadas pelo [StashSage](https://rheinze08.github.io/StashSage/). As armaduras são separadas pelo tipo de defesa. O cálculo considera os pesos, as médias e as escalas de cada coluna e aplica a janela de preços indicada no pacote.

- **Preço** é a mediana dos dez anúncios em ex, conforme o câmbio da amostra. A faixa central vai do terceiro ao oitavo preço em ordem crescente. O aviso de alta dispersão aparece quando o oitavo supera cinco vezes o terceiro. Abra o Trade para comparar as ofertas atuais.
- **Data do modelo** indica o treino do conjunto. Os anúncios podem ser anteriores. O algoritmo é uma implementação própria de vizinhos próximos e dispensa o serviço de previsão, a chave e o aplicativo do StashSage.
- **Cobertura** inclui armas, armaduras, escudos, focos, anéis, amuletos, cintos e aljavas compatíveis. O Prisma exige nível do item 65 ou superior, pelo menos dois atributos válidos além dos totais e no máximo um atributo ignorado. Nesse último caso, exige pelo menos três reconhecidos. A distância quadrática ponderada do décimo vizinho deve ser de até 0,64. São critérios de triagem do Prisma.
- **Confiabilidade** exige que todos os atributos da amostra tenham sido considerados e que os anúncios passem pelo teste de dispersão. Com um atributo ignorado ou alta dispersão, a mediana continua visível como referência e a indicação fica em **Revisar** em qualquer perfil. O mesmo vale para um modelo vencido ou uma comparação ainda em andamento.
- **Limites** incluem bases normais, mágicos, joias, estados especiais, runas inseridas e atributos não traduzidos. A comparação pode deixar de fora diferenças importantes, como a base exata e o espaço livre para crafting. Os dados de anúncios favorecem peças que alguém já considerou vendáveis. A estimativa pode supervalorizar itens comuns.

### Únicos, moedas e materiais

[Catalogo.cs](Catalogo.cs) usa a [API pública do PoE2Scout](https://github.com/poe2scout/poe2scout#api). A unidade de referência é verificada no catálogo da própria liga. O valor de uma pilha usa a quantidade atual. Para um único compatível, o nome e a base devem coincidir. A cotação geral não diferencia todos os valores de atributos. Há traduções para moedas, materiais e alguns únicos em português. Se um nome não for reconhecido, tente a cópia em inglês.

**Materiais** indica o valor estimado dos produtos da bancada. A indicação continua disponível com prioridade para ouro. Se houver sobra de qualidade, a faixa inclui a possibilidade de outra unidade. O Prisma não estima a quantia em ouro que o NPC vai pagar. Ausência de preço, liga incorreta, variante ambígua e falha de conexão nunca são interpretadas como preço zero.

### Conferência no jogo

**Comparar no Trade** abre o site oficial no navegador, com filtros parciais gerados por [Trade.cs](Trade.cs). Confirme a liga, os filtros, a corrupção, a qualidade, a base e o nível do item. O site pode pedir login. O Prisma não consulta os endpoints internos do Trade.

- Para únicos identificados e bases normais, a consulta por nome exige a cópia do jogo em inglês. Para bases normais de craft em português, o link usa a categoria e o nível quando disponíveis.
- Para equipamentos mágicos ou raros de categorias reconhecidas, a busca considera a classe, a raridade e até três modificadores explícitos reconhecidos. Usa o movimento integral e 90% dos outros valores selecionados, arredondados para baixo. Entre os filtros estão vida, Espírito, resistências e atributos.
- Para bases com espaço, a busca pede nível do item a partir de 83. A contagem confirmada também aplica os filtros de prefixos e sufixos livres. Os filtros de vagas ficam de fora se a leitura for estimada. As [categorias de equipamento](https://github.com/Kvan7/Exiled-Exchange-2/blob/master/renderer/src/web/price-check/trade/pathofexile-trade.ts) e os [identificadores de vagas](https://github.com/mttzzz/poe2-oracle/blob/df91fdaf265be682a4f0328563c01d0919679213/crates/stat-filters/src/lib.rs) podem mudar com o Trade.
- Quando faltam filtros compatíveis, o botão passa a dizer **Abrir Trade da liga**. Para buscar pela própria peça dentro do jogo, experimente **Shift + Alt + clique**. O formato dos links externos pode mudar e a interpretação dos filtros pelo site não foi validada ao vivo.

## Privacidade e funcionamento

A triagem no jogo começa desativada. Ao ativá-la, [Windows.cs](Windows.cs) recebe notificações de cópia do Windows. A leitura automática exige o PoE 2 em primeiro plano, uma sequência nova de cópia e Ctrl+C pressionado. Se o Windows informar outra aplicação como dona da cópia, o evento é descartado. Cada comando lê o texto uma única vez. Não há captura de tela, envio de teclas, acesso à memória ou aos arquivos do jogo. O aplicativo não precisa de senha, cookie ou chave de API.

O histórico contém até 30 cópias reconhecidas em memória. A repetição imediata da mesma peça atualiza sua entrada. Nenhum arquivo de histórico é salvo. A área de transferência do próprio Windows permanece inalterada pelo Prisma. Só o botão do Trade abre o navegador, com a liga e os critérios aplicáveis. O link não inclui a cópia completa nem notas do item.

Com a cotação ligada, [Mercado.cs](Mercado.cs) e [Fontes.cs](Fontes.cs) usam tabelas públicas. A cotação pode começar com o exemplo inicial. As requisições automáticas não incluem o texto, nome, atributos ou notas do item.

- O PoE2Scout recebe pedidos da lista de ligas e do catálogo da liga pública correspondente. O catálogo fica em memória por 15 minutos e é renovado sob demanda. Se a rede falhar, o Prisma identifica a leitura antiga com **Cache** por até seis horas. O preço de revenda vencido serve apenas como referência e a indicação passa para **Revisar**. Ao fechar, o catálogo é descartado.
- O pacote de raros fica em `%LOCALAPPDATA%\PrismaPoE2`. A [edição 1.0.4](https://github.com/rheinze08/StashSage/releases/tag/v1.0.4) tem aproximadamente 55 MB e corresponde a Conquerors of Wraeclast. A primeira execução pode baixar o pacote. A consulta ao manifesto público de atualizações é diária, sob demanda, com espera de 30 minutos após falha. Cada edição é conferida pelo tamanho, pelo SHA-256 e pelo formato. O programa lê dados numéricos do ZIP sem extrair ou executar programas. Arquivos de versões anteriores podem ser removidos com o Prisma fechado. O limite de idade do modelo é de 14 dias e a liga precisa coincidir.
- O pacote é obtido do autor. Seus dados e os programas de terceiros ficam fora deste repositório. Consulte o [aviso de licença do projeto StashSage](StashSage-LICENSE.txt).

## Compilar e testar

Requer Windows 10 ou 11 de 64 bits com .NET Framework 4.8, WPF e PowerShell. O [script de compilação](compilar.ps1) usa o compilador C# que acompanha o Framework, sem NuGet ou SDK adicional. Execute a partir da raiz deste repositório.

```powershell
.\poe\triagem\compilar.ps1 -Testar
.\poe\triagem\bin\Prisma.exe
```

O script gera `bin\Prisma.exe` com [a janela principal](Prisma.xaml) e [o aviso](Aviso.xaml) embutidos. Apenas esse executável é necessário para uso local. Os binários são gerados localmente e ficam fora do Git. Feche o executável da pasta de saída antes de recompilar.

- Sem parâmetros, o script compila apenas o aplicativo.
- `-Testar` também compila e executa `bin\PrismaTests.exe`. [MotorTests.cs](MotorTests.cs) valida exemplos sintéticos e proteção de itens. [TradeTests.cs](TradeTests.cs) decodifica as consultas sem acesso à rede. [Testes.cs](Testes.cs) verifica a repetição de cópias, a interface, os avisos, os ajustes e o histórico. Os testes não leem a área de transferência e não simulam teclas no cliente.
- [PerfisTests.cs](PerfisTests.cs) valida limites, gravação, restauração e falhas de arquivo em uma pasta temporária isolada. A suíte de interface também verifica o perfil ao reabrir, o ajuste durante consultas pendentes e a atualização do histórico sem repetir consultas.
- [AtributosTests.cs](AtributosTests.cs), [CatalogoTests.cs](CatalogoTests.cs) e [MercadoTests.cs](MercadoTests.cs) testam interpretação, preços, pisos antes do arredondamento, vizinhos, falha de rede, validade do cache e isolamento por liga. Os testes padrão são offline.
- `-Mercado` acrescenta consultas reais ao PoE2Scout, ao manifesto do StashSage e ao pacote de raros, que pode ser baixado para o cache local. Usa itens fictícios de Conquerors of Wraeclast. Uma mudança de liga ou de cobertura das fontes pode exigir atualizar os testes.
- [AfixosTests.cs](AfixosTests.cs) e [CraftTests.cs](CraftTests.cs) verificam a leitura em português e inglês, implícitos, híbridos, limites alterados, níveis 82 e 83, encaixes, prioridade por ouro e simulações com dados sintéticos.
- `-Previas` desenha as janelas em PNG na pasta `bin`. As imagens deste guia vêm de `bin\Trade.png`, `bin\abaixo.png` e `bin\craft.png` com `-Mercado -Previas`. A segunda prévia exige uma cotação confiável das botas abaixo de 250 ex. A suíte online compara o destino das botas com e sem encaixe nos pisos de 50 e 250 ex. O teste também recria `bin\Prisma.ico` a partir da marca vetorial da janela. Para atualizar o ícone do executável, copie esse arquivo para a pasta do script e compile novamente. A integração de Ctrl+C e Ctrl+Alt+C com o cliente real precisa ser conferida em jogo.

## Referências

A implementação independente segue os [critérios de triagem do projeto](../mirror/loot.md), o [gerador de links do Trade](../trade2/README.md) e a [política da GGG para ferramentas de terceiros](https://www.pathofexile.com/developer/docs#policy). O formato da cópia foi conferido em [exemplos de equipamentos em inglês](https://github.com/S-Borkowski/ExilePact2/blob/main/docs/RUNTIME_DATA_MODELS.md#item-text-ctrlaltc-and-ctrlc) e [um relato em português](https://github.com/Kvan7/Exiled-Exchange-2/issues/1123). Os identificadores de filtros foram verificados nos dados de [modificadores do Exiled Exchange 2](https://github.com/Kvan7/Exiled-Exchange-2/blob/master/renderer/public/data/en/stats.ndjson). Consulte também a [bancada de Salvage](https://www.poe2wiki.net/wiki/Salvage_Bench) e as [mudanças na busca por item e nos catalisadores](https://poe2db.tw/us/Version_0.5.0).

Path of Exile é da Grinding Gear Games. O Prisma não tem vínculo com a empresa nem seu endosso.
