# Guias de Monge para o Build Planner do PoE 2

## Locke — Rare Dagger Decay — Acolyte of Chayula

[`locke.py`](locke.py) adapta a variante **Rare Dagger Decay Chayula Detonator (Imported)** do [guia de Locke](https://mobalytics.gg/poe-2/profile/fresh-mask-0j0z8d/builds/390c4825-b8f9-4de4-8159-4e60475570cf), de 24/12/2026. Gera um guia em português para o cliente 1.0, preservando a atribuição, o link, as sugestões de equipamentos e os dois conjuntos. A variante experimental de crítico fica de fora.

Use Python 3.10 ou superior, sem instalar pacotes. Salve o ZIP de **Build Planner Export → Download Build File** como `locke.zip` e baixe o [tree.json de PoB 2 para a versão 1.0](https://raw.githubusercontent.com/PathOfBuildingCommunity/PathOfBuilding-PoE2/2e216b11fc941eb494bbd5ac59c4d72723766a0d/src/TreeData/1_0/tree.json) como `tree.json`. A entrada também pode ser o `.build` original da variante. O conversor opera localmente e mantém os arquivos dos autores fora do controle de versão.

Execute na raiz do repositório, com os dois arquivos na pasta atual. O primeiro comando Python cria o guia na pasta existente do jogo e recusa sobrescritas. O segundo lê o arquivo instalado e compara o conteúdo com o resultado esperado. O último executa os testes de integridade em memória.

```powershell
$pasta = Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'My Games\Path of Exile 2\BuildPlanner'
$guia = Join-Path $pasta 'Locke - Rare Dagger Decay - Chayula.build'
python poe/buildplanner/locke.py locke.zip tree.json $guia
python poe/buildplanner/locke.py locke.zip tree.json $guia --conferir
python poe/buildplanner/testar_locke.py locke.zip tree.json
```

A exportação inclui repetições de passivas já comuns nos dois conjuntos, escolhas de atributos repetidas e marcadores de missões. O guia conserva cada passiva da árvore uma vez, mantendo a especialização da primeira ocorrência. Os caminhos precisam ser válidos com cada arma isoladamente. São 96 passivas comuns e 16 por arma, totalizando 112 ativas por vez, além de 8 de ascendência. Se o autor alterar a distribuição, o conversor poderá exigir revisão.

No jogo, abra **P → Build Planner → Locke - Rare Dagger Decay - Chayula**. A troca de ascendência e a alocação continuam manuais. Selecione **Choice of Power** em Lucid Dreaming. Use as adagas no conjunto I e Benevolence com Deathrattle no II. O [formato da GGG](https://www.pathofexile.com/developer/docs/game#buildplanner) ainda tem limitações com gemas Meta. As duas maldições aparecem como habilidades separadas. Monte **Blasphemy** com **Despair**, **Temporal Chains**, **Ritualistic Curse** e **Magnified Area II** conforme a dica em Whispers of Doom.

## Sargetwo — Monge de nível 45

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
