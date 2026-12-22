# Cosméticos de Path of Exile 1 em Path of Exile 2

[Galeria de Quarterstaff](lista/quarterstaff.md) reúne as prévias oficiais e os vídeos de 19 skins. A página é estática e requer internet para exibir as imagens da loja.

[Ofertas para todas as classes](lista/compras.md) · [Preços em CSV](lista/compras.csv)

Execute `python -B poe/compras.py` na raiz com Python 3.11 e acesso HTTPS. O script cruza `lista/cosmeticos.csv` com os indicadores de ambos os jogos do poe.fashion, as confirmações locais em `monge_global_*.json` e as lojas oficiais. Aceita ofertas pessoais ativas em pontos, avulsas ou em pacotes de armadura, com confirmação de uso global. Uma oferta na loja do PoE 2 ou uma etiqueta PoE2 da loja também confirma o uso. A execução substitui `lista/compras.md` e `lista/compras.csv`. O CSV repete o preço do pacote por peça quando não há venda individual. A página agrupa conjuntos e exibe apenas links de loja.

[Consultar o índice por origem e categoria](lista/README.md) · [Baixar a tabela completa em CSV](lista/cosmeticos.csv)

[Cosméticos para o Monge](lista/monge.md) reúne apenas visuais com uso confirmado no PoE 2 global e oferta ativa em pontos na data indicada. Cada preço abre a loja oficial. No PC, use a mesma subconta e selecione o modelo indicado quando houver variantes. O [CSV do Monge](lista/monge.csv) repete o preço integral do pacote em cada peça incluída.

Para atualizar só os preços e a seleção, execute `python -B poe/gerar_lista.py --precos-monge` na raiz do repositório. O processo completo também executa essa etapa. O módulo `lojas_monge.py` consulta por HTTPS os catálogos oficiais de microtransações (`game=poe1` e `game=poe2`), cruza as ofertas com `poe/lista/cosmeticos.csv` e as confirmações de uso em `monge.py` e gera `monge.md` e `monge.csv` em `poe/lista`. A seleção prioriza o menor preço encontrado e, em caso de empate, a loja do PoE 2. A disponibilidade pode mudar após a consulta.

Na [lista principal de conjuntos](lista/poe1.md#conjuntos-de-armadura), cada linha mostra o elmo, o peitoral, as luvas e as botas da mesma armadura. As alternativas disponíveis aparecem juntas no respectivo espaço. As outras listas usam a mesma apresentação. Cada peça tem um link para sua ficha no PoE 2. O CSV mantém os nomes em português e inglês, as fichas dos dois jogos e a coluna **Conjunto de armadura** para filtrar as peças.

## Como interpretar

- **Histórico do PoE 1.** Um nome presente numa captura anterior ao acesso antecipado, um passe de Kirac, uma recompensa de corrida ou uma coleção associada ao primeiro jogo sustentam a atribuição. As fontes históricas atestam presença até a data da captura. A data exata de lançamento de cada variante pode ser anterior ou posterior ao primeiro registro do nome.
- **Estreia sem identificação.** O cruzamento sustenta a compatibilidade e as fontes consultadas deixam em aberto qual jogo recebeu o item primeiro.
- **Lançamentos do PoE 2.** Itens relacionados a um lançamento ou caixa do segundo jogo também podem estar na coleção de quem joga PoE 1. O tema e a origem ajudam a identificar a coleção.
- **Complementos.** Incluem objetos de refúgio gratuitos, itens de perfil e registros com disponibilidade regional ou especial. Uma decoração gratuita pode acompanhar uma base de refúgio paga. O catálogo documenta a compatibilidade por item. A plataforma, a região, a posse na conta e a disponibilidade na loja afetam o acesso individual.

As contagens de registros e os totais por categoria incluem cada peça individual. A coluna de conjuntos conta as famílias visuais. Algumas famílias têm capuzes, elmos ou peitorais alternativos vendidos separadamente. As variantes com o mesmo nome e artes distintas recebem um identificador na coluna **Variante** do CSV. Abas de baú, caixas fechadas, transferências de visual consumíveis e registros identificados como internos ficam fora das contagens. A existência de um item nos dados do jogo oferece evidência de compatibilidade, sujeita a diferenças entre versões e ao que foi efetivamente liberado pela GGG.

## Fontes e método

O módulo `armaduras.py` compara os nomes de família em inglês entre espaços de armadura e reconhece as designações específicas de algumas peças. Stormborne reúne quatro variações de peitoral que compartilham as outras peças. Glimmerwood e Midnight Pact aparecem com a peça de cabeça encontrada no catálogo. [Stormborne](https://itemshop.gg/path-of-exile-2/catalogue/chaotic-stormborne-armour-pack) · [Glimmerwood](https://poedb.tw/us/Glimmerwood) · [Midnight Pact](https://poedb.tw/us/Midnight_Pact)

1. O módulo `catalogo.py` cruza os catálogos de ambos os jogos pela ficha e pela arte. Quando a arte muda, consulta os indicadores de disponibilidade por jogo na ficha de detalhe. Também trata nomes diferentes para o mesmo identificador. O índice em português fornece a localização do PoE 2. [PoEDB](https://poedb.tw/us/Microtransactions) · [PoE2DB](https://poe2db.tw/us/Microtransactions) · [PoE2DB em português](https://poe2db.tw/pt/Microtransactions)
2. O módulo `fashion.py` lê as categorias exibidas pela wiki para agrupar as aparências conforme o uso no PoE 2. O módulo `refugios.py` cruza as bases que o diretório de refúgios indica para ambos os jogos com os nomes de suas áreas em português. [poe.fashion](https://poe.fashion/cosmetics-wiki) · [Path of Hideouts](https://pathofhideouts.com/bases/)
3. O módulo `legado.py` compara os nomes em inglês com a captura histórica do PoEDB e com as ofertas da loja arquivadas por Shadow-Bot. O gerador complementa as atribuições com campanhas, pacotes, desafios e notas de atualização identificados. [PoEDB em agosto de 2024](https://web.archive.org/web/20240827095832/https://poedb.tw/us/Microtransactions) · [Loja em fevereiro de 2022](https://gist.github.com/Shadow-Bot/9b64e0f0452001883cb341fee975c12b/b867a86f04dc9c075577c9119edfc3a9fee8315e) · [Passe de Kirac](https://poedb.tw/us/Kiracs_Vault)
4. A GGG documenta as pegadas restantes, o refúgio da ExileCon 2023 e os talismãs de corrida na versão 1.0. Exemplos de concessões confirmadas antes disso incluem as molduras de retrato, o Invisible Buff Effect e o tocador de música do refúgio. [Notas da 1.0](https://pathofexile2.com/community/post/683) · [Notas da 0.5](https://www.pathofexile.com/forum/view-thread/3932540#microtransactionchanges) · [Notas da 0.2](https://www.pathofexile.com/forum/view-thread/3740562#microtransactionchanges) · [Diferenças de uso da caixa Dawn of the Hunt](https://www.pathofexile.com/forum/view-thread/3789426)

## Reproduzir a consulta

Execute o comando abaixo a partir da raiz do repositório, com Python 3.9 ou superior e acesso HTTPS às fontes. O download histórico no Windows também pode usar o `curl.exe` do sistema para validar o certificado pelo repositório de confiança do Windows.

```sh
python -B poe/gerar_lista.py
```

A consulta lê páginas públicas sem autenticação. Cria ou substitui o CSV UTF-8 com BOM e as páginas Markdown em `poe/lista/`. Para gravar em outra pasta, passe `--saida PASTA`. A data registrada é a da execução. Para abrir o CSV por importação, escolha vírgula como delimitador.

Na mesma execução, `monge.py` gera `monge.md` e `monge.csv`. Cruza a seleção temática de `monge_equipamento.json` e `monge_efeitos.json` com as confirmações registradas em `monge_global_*.json`. Cada confirmação identifica a peça, a variante ou o conjunto que a fonte documenta. Uma regra de conjunto abrange as quatro peças padrão. Registre capuzes e peitorais alternativos por nome e use o identificador da variante para artes homônimas. As confirmações da loja registram a oferta observada na consulta com `game=poe2`, incluindo a composição dos pacotes. Para atualizar a seleção, registre a evidência e o link e execute o gerador. [Catálogo oficial de ofertas do PoE 2](https://pathofexile2.com/api/shop-microtransactions?game=poe2)

Path of Exile, os nomes e os itens de jogo pertencem à Grinding Gear Games. A compilação de nomes, categorias e correspondências credita PoEDB e PoE2DB e mantém a licença indicada por esses sites para seu conteúdo wiki. [CC BY-NC-SA 3.0](https://creativecommons.org/licenses/by-nc-sa/3.0/)
