# Três buscas de equipamento para os primeiros mapas

[Guia de comércio](loot.md) · [Rotina](rotina.md) · [Como gerar outras buscas](../trade2/README.md)

Exemplos para Conquerors of Wraeclast SC. Os filtros pedem equipamento raro sem corrupção que exija no máximo nível 74, com teto ilustrativo de 20 Exalted por item. A pesquisa aceita ofertas de compra imediata e presenciais. A quantidade disponível e o preço dependem do momento. Os links foram montados localmente e podem exigir login. Se o site não aplicar a busca, use os mesmos campos no Market.

| Link para o Trade oficial | Filtros adicionais | Antes de comprar |
|---|---|---|
| [Anel com caos e vida][anel] | Ring, pelo menos 20% de resistência a caos explícita e 65 de vida | Acrescente o mínimo de fogo que a substituição exige. Uma base de ametista pode somar caos implícito |
| [Cinto com caos, força e vida][cinto] | Belt, 20% de resistência a caos explícita, 5 de força e 80 de vida | Verifique capacidade de charms, atributos perdidos e os dois conjuntos de armas |
| [Anel de ametista com fogo e vida][ametista] | Amethyst Ring, 70 de vida e 20% de fogo | O implícito de caos sozinho pode não bastar. Verifique o total de caos ou acrescente o filtro explícito |

Para comparar outras moedas, remova o filtro de preço em ex e repita em Chaos ou Divine com um teto convertido na cotação do jogo. As ofertas filtradas por ex não representam todo o estoque.

## Amostra de anúncios de 23/12/2026

Conferi os três links no Trade oficial. A primeira pesquisa encontrou 33 resultados, a segunda 6 e a última 275. São preços pedidos naquele momento. Os anúncios podem sair ou mudar de preço.

| Exemplo visto | Linhas de interesse | Preço pedido | O que ainda precisa conferir |
|---|---|---:|---|
| Lazuli Ring | 68 de vida, 23% de caos, 95 de evasão e 15% de raridade | 1 ex | Sem fogo. Verifique a margem depois de tirar o anel anterior |
| Long Belt | 119 de vida, 31 de força e 22% de caos | 5 ex | Apenas um encaixe de charm no anúncio. Pode desativar outra proteção |
| Amethyst Ring | 112 de vida, 158 de mana, 13 de força, 32% de fogo e 11% de caos | 1 ex | O caos vem do implícito. Compare o déficit restante com o de outro anel |

Um item de 1 ex que mantém a defesa atual e resolve uma exigência costuma ser uma boa compra de transição. Verifique o preço em ouro, as exigências de nível e atributos e os modificadores que deixam de contribuir.

## Reproduzir os links

Na raiz do repositório com Python 3.11 ou posterior, os comandos abaixo imprimem os links em JSON. Usam o [utilitário local](../trade2/consultar.py) sem rede, gravação de arquivo ou transação. Os mínimos explícitos usam os [identificadores dos modificadores](https://github.com/PathOfBuildingCommunity/PathOfBuilding-PoE2/blob/dev/src/Data/ModItem.lua). Altere valores e liga conforme a necessidade.

```sh
python -B poe/trade2/consultar.py --liga "Conquerors of Wraeclast" --categoria accessory.ring --mod explicit.stat_2923486259=20 --mod vida=65 --raridade rare --sem-corrupcao --nivel-max 74 --moeda exalted --preco-max 20 --json
python -B poe/trade2/consultar.py --liga "Conquerors of Wraeclast" --categoria accessory.belt --mod explicit.stat_2923486259=20 --mod explicit.stat_4080418644=5 --mod vida=80 --raridade rare --sem-corrupcao --nivel-max 74 --moeda exalted --preco-max 20 --json
python -B poe/trade2/consultar.py --liga "Conquerors of Wraeclast" --base "Amethyst Ring" --mod vida=70 --mod res-fogo=20 --raridade rare --sem-corrupcao --nivel-max 74 --moeda exalted --preco-max 20 --json
```

[anel]: https://www.pathofexile.com/trade2/search/poe2/Conquerors%20of%20Wraeclast?q=%7B%22query%22%3A%7B%22status%22%3A%7B%22option%22%3A%22available%22%7D%2C%22filters%22%3A%7B%22type_filters%22%3A%7B%22filters%22%3A%7B%22category%22%3A%7B%22option%22%3A%22accessory.ring%22%7D%2C%22rarity%22%3A%7B%22option%22%3A%22rare%22%7D%7D%7D%2C%22req_filters%22%3A%7B%22filters%22%3A%7B%22lvl%22%3A%7B%22max%22%3A74%7D%7D%7D%2C%22misc_filters%22%3A%7B%22filters%22%3A%7B%22corrupted%22%3A%7B%22option%22%3A%22false%22%7D%7D%7D%2C%22trade_filters%22%3A%7B%22filters%22%3A%7B%22price%22%3A%7B%22option%22%3A%22exalted%22%2C%22max%22%3A20%7D%7D%7D%7D%2C%22stats%22%3A%5B%7B%22type%22%3A%22and%22%2C%22filters%22%3A%5B%7B%22id%22%3A%22explicit.stat_2923486259%22%2C%22value%22%3A%7B%22min%22%3A20%7D%2C%22disabled%22%3Afalse%7D%2C%7B%22id%22%3A%22explicit.stat_3299347043%22%2C%22value%22%3A%7B%22min%22%3A65%7D%2C%22disabled%22%3Afalse%7D%5D%7D%5D%7D%2C%22sort%22%3A%7B%22price%22%3A%22asc%22%7D%7D
[cinto]: https://www.pathofexile.com/trade2/search/poe2/Conquerors%20of%20Wraeclast?q=%7B%22query%22%3A%7B%22status%22%3A%7B%22option%22%3A%22available%22%7D%2C%22filters%22%3A%7B%22type_filters%22%3A%7B%22filters%22%3A%7B%22category%22%3A%7B%22option%22%3A%22accessory.belt%22%7D%2C%22rarity%22%3A%7B%22option%22%3A%22rare%22%7D%7D%7D%2C%22req_filters%22%3A%7B%22filters%22%3A%7B%22lvl%22%3A%7B%22max%22%3A74%7D%7D%7D%2C%22misc_filters%22%3A%7B%22filters%22%3A%7B%22corrupted%22%3A%7B%22option%22%3A%22false%22%7D%7D%7D%2C%22trade_filters%22%3A%7B%22filters%22%3A%7B%22price%22%3A%7B%22option%22%3A%22exalted%22%2C%22max%22%3A20%7D%7D%7D%7D%2C%22stats%22%3A%5B%7B%22type%22%3A%22and%22%2C%22filters%22%3A%5B%7B%22id%22%3A%22explicit.stat_2923486259%22%2C%22value%22%3A%7B%22min%22%3A20%7D%2C%22disabled%22%3Afalse%7D%2C%7B%22id%22%3A%22explicit.stat_4080418644%22%2C%22value%22%3A%7B%22min%22%3A5%7D%2C%22disabled%22%3Afalse%7D%2C%7B%22id%22%3A%22explicit.stat_3299347043%22%2C%22value%22%3A%7B%22min%22%3A80%7D%2C%22disabled%22%3Afalse%7D%5D%7D%5D%7D%2C%22sort%22%3A%7B%22price%22%3A%22asc%22%7D%7D
[ametista]: https://www.pathofexile.com/trade2/search/poe2/Conquerors%20of%20Wraeclast?q=%7B%22query%22%3A%7B%22status%22%3A%7B%22option%22%3A%22available%22%7D%2C%22filters%22%3A%7B%22type_filters%22%3A%7B%22filters%22%3A%7B%22rarity%22%3A%7B%22option%22%3A%22rare%22%7D%7D%7D%2C%22req_filters%22%3A%7B%22filters%22%3A%7B%22lvl%22%3A%7B%22max%22%3A74%7D%7D%7D%2C%22misc_filters%22%3A%7B%22filters%22%3A%7B%22corrupted%22%3A%7B%22option%22%3A%22false%22%7D%7D%7D%2C%22trade_filters%22%3A%7B%22filters%22%3A%7B%22price%22%3A%7B%22option%22%3A%22exalted%22%2C%22max%22%3A20%7D%7D%7D%7D%2C%22stats%22%3A%5B%7B%22type%22%3A%22and%22%2C%22filters%22%3A%5B%7B%22id%22%3A%22explicit.stat_3299347043%22%2C%22value%22%3A%7B%22min%22%3A70%7D%2C%22disabled%22%3Afalse%7D%2C%7B%22id%22%3A%22explicit.stat_3372524247%22%2C%22value%22%3A%7B%22min%22%3A20%7D%2C%22disabled%22%3Afalse%7D%5D%7D%5D%2C%22type%22%3A%22Amethyst+Ring%22%7D%2C%22sort%22%3A%7B%22price%22%3A%22asc%22%7D%7D
