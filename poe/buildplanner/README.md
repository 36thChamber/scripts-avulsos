# Monge de nível 45 no Build Planner do PoE 2

`preparar.py` adapta a etapa **Lvl45WhirlingAssaultSwap** do [guia de Sargetwo](https://mobalytics.gg/poe-2/profile/sargetwo/builds/the-best-monk-leveling-for-1-0?ws-ngf5-f7d82102-7e77-4a44-ad24-33b67e8ae7bf=activeVariantId%2C1) ao [formato do Build Planner da GGG](https://www.pathofexile.com/developer/docs/game#buildplanner). O arquivo gerado serve de referência na campanha para o Monge com ascendência Martial Artist. A alocação e o reembolso continuam manuais.

## Como gerar o arquivo

Use Python 3.10 ou superior, apenas com a biblioteca padrão. O programa roda localmente. Baixe os dois arquivos de entrada antes de executar.

1. Abra **Build Planner Export → Download Build File** no guia de Sargetwo. Salve o ZIP como `monge.zip` na pasta atual. Também é possível passar apenas o arquivo `.build` da variante de nível 45.
2. Salve o [tree.json da versão 1.0](https://raw.githubusercontent.com/PathOfBuildingCommunity/PathOfBuilding-PoE2/2e216b11fc941eb494bbd5ac59c4d72723766a0d/src/TreeData/1_0/tree.json) do Path of Building Community como `tree.json` na mesma pasta. A versão está fixada para que futuros ajustes na árvore não alterem o resultado.
3. A partir da raiz deste repositório, execute os comandos abaixo no PowerShell. O segundo comando confere a variante com os mesmos dados.

```powershell
python poe/buildplanner/preparar.py monge.zip tree.json monge-45.build
python poe/buildplanner/conferir.py monge.zip tree.json monge-45.build
```

O primeiro comando cria um arquivo UTF-8 novo e preserva as entradas. Recusa um destino que já exista. O segundo lê a saída, compara com as entradas e testa situações de erro em memória. Os materiais de terceiros ficam com o jogador e seguem as condições dos autores originais.

No Windows, coloque a saída em `Documentos\My Games\Path of Exile 2\BuildPlanner`. Use a pasta Documentos que o sistema reconhece, inclusive quando ela estiver no OneDrive. No jogo, use **P → Build Planner → Sargetwo - Monk 45+ - Giro e Oil Barrage**.

## O que o programa confere

A exportação de dezembro de 2026 contém 50 passivas compartilhadas, 5 de cada conjunto e 4 da ascendência. Depois delas aparecem 23 entradas de atributo, 13 repetidas e 10 que não fazem parte do caminho previsto. O programa aceita os 64 nós sem essa lista ou elimina a lista final se corresponder ao padrão verificado. Confere os IDs e os caminhos de cada arma separadamente, incluindo a conexão das passivas comuns ao início do Monge. Uma alteração nos dados pode exigir nova revisão do guia.

O arquivo mantém a autoria e a referência do guia, com dicas em português para as passivas e quatro gemas. O planejador da GGG não oferece suporte a gemas Meta. Configure Pounce, Blasphemy e Hand of Chayula manualmente se quiser usá-las. Rend vem da forma Wyvern e Hollow Focus vem da ascendência.

## Como jogar

- **Conjunto I** — Quarterstaff, ramo de Disciplined Training. Use Whirling Assault nos grupos. Charged Staff consome as cargas que você precisará contra o chefe.
- **Conjunto II** — Talismã em Wyvern, ramo de Kite Runner. Com Hollow Focus ativo, use Devour nos sinos ou cadáveres. Junte duas ou três cargas, acerte Rend no chefe e canalize Oil Barrage. Solte para se esquivar e repor as cargas.
- **Passivas** — Os dois caminhos especializados utilizam cinco pontos do total de pontos, com uma alocação diferente por arma. O objetivo é ter 55 passivas ativas por vez, além da ascendência. Ajuste os atributos conforme os requisitos dos dois conjuntos.
