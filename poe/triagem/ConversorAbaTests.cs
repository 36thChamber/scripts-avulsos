// Exportações fictícias. O teste usa a desserialização do importador sem
// abrir arquivos, consultar anúncios ou ler a área de transferência.
using System;
using System.Text;
using System.Web.Script.Serialization;
using Objeto = System.Collections.Generic.Dictionary<string, object>;

namespace Triagem
{
    internal static class ConversorAbaTests
    {
        static void Exigir(bool ok, string caso)
        {
            if (!ok) throw new Exception("Conversor da aba: " + caso);
        }

        static Objeto Item(string json)
        {
            return (Objeto)new JavaScriptSerializer().DeserializeObject(json.Replace('\'', '"'));
        }

        static Resultado Ler(Objeto item)
        {
            string texto = ConversorAba.Texto(item);
            var resultado = Motor.Avaliar(texto, false);
            Exigir(resultado != null && !texto.Contains("PRIVADO"), "texto inválido ou com metadados");
            return resultado;
        }

        internal static void Run()
        {
            const string copia = "Classe do Item: Moedas Acumuláveis\nRaridade: Moeda\nOrbe Divino\n--------\nTamanho da Pilha: 3/10";
            const string outra = "Rarity: Currency\nExalted Orb\n--------\nStack Size: 2/20";
            var item = Item(@"{'extended':{},'id':'PRIVADO','note':'PRIVADO','seller':'PRIVADO'}");
            var ext = (Objeto)item["extended"];
            ext["text"] = Convert.ToBase64String(Encoding.UTF8.GetBytes(copia + "\n--------\nNota: PRIVADO\nPRIVADO"));
            item["text"] = outra;
            Exigir(ConversorAba.Texto(item) == copia, "a cópia UTF-8 válida tem prioridade e não leva a nota");
            ext["text"] = "não é base64";
            Exigir(Ler(item).Nome == "Exalted Orb", "texto alternativo com classe inferida");
            ext["text"] = "/w==";
            item["text"] = "não é uma cópia";
            item["itemText"] = copia + "\nNote: PRIVADO";
            Exigir(Ler(item).Nome == "Orbe Divino", "UTF-8 inválido e cópia em itemText");
            item["identified"] = false;
            Exigir(ConversorAba.Texto(item) == null, "identificação tem precedência sobre o texto");

            var pilha = Item(@"{'frameType':5,'typeLine':'Divine Orb','stackSize':4,'maxStackSize':10,
                'properties':[{'name':'Stack Size','values':[['4/10',0]]}]}");
            string texto = ConversorAba.Texto(pilha);
            var catalogo = new Catalogo(@"[{""Text"":""Exalted Orb"",""CategoryApiId"":""currency"",""ApiId"":""exalted"",""CurrentPrice"":1},
                {""Text"":""Divine Orb"",""CategoryApiId"":""currency"",""ApiId"":""divine"",""CurrentPrice"":20}]");
            var preco = catalogo.Consultar(Ler(pilha), texto);
            Exigir(preco != null && preco.ValorEx == 80, "preço de quatro unidades, sem duplicar a propriedade");
            pilha["stackSize"] = 5;
            Exigir(ConversorAba.Texto(pilha) == null, "pilha contraditória");
            pilha.Remove("properties");
            Exigir(ConversorAba.Texto(pilha).Contains("Stack Size: 5/10"), "quantidade pelos campos numéricos");
            pilha["stackSize"] = 11;
            Exigir(ConversorAba.Texto(pilha) == null, "quantidade excede capacidade");
            var conflito = new Objeto { { "text", Prisma.Samples[0] }, { "ilvl", 83 } };
            Exigir(ConversorAba.Texto(conflito) == null, "conflito no nível de craft");

            var unico = Item(@"{'name':'Caça-cabeças','typeLine':'Cinto Pesado','identified':true,
                'frameTypeId':'Unique','ilvl':79,'id':'PRIVADO','note':'PRIVADO','forum_note':'PRIVADO'}");
            var r = Ler(unico);
            Exigir(r.Nome == "Caça-cabeças" && r.Base == "Cinto Pesado" && r.Classe == "Belts" &&
                r.Raridade == "Único" && r.Destino == "Trade", "único identificado por nome e base em português");
            unico["corrupted"] = true;
            Exigir(Ler(unico).Destino == "Revisar", "corrupção preservada");

            var raro = Item(@"{'name':'Ember Trail','baseType':'Iron Greaves','identified':true,
                'rarity':'Rare','ilvl':79,'sockets':[{'type':'rune','group':0}],
                'properties':[{'name':'[Armour]','values':[['128',1]]},{'name':'Quality','values':[['+10%',1]]}],
                'implicitMods':['+12% to Cold Resistance'],
                'explicitMods':[{'description':'30% increased Movement Speed'},{'description':'+90 to maximum [Life|Life]'},
                '+27% to Fire Resistance']}");
            r = Ler(raro);
            texto = ConversorAba.Texto(raro);
            Exigir(r.Classe == "Boots" && r.Nivel == 79 && r.Encaixes == 1 && r.Qualidade == 10 &&
                r.Destino == "Trade" && texto.Contains("Cold Resistance (implicit)") &&
                Atributos.Extrair(r, texto) != null, "propriedades, mods, encaixe e comparação de raro");
            raro["socketedItems"] = new object[] { new Objeto() };
            Exigir(ConversorAba.Texto(raro) == null, "encaixe ocupado");
            raro.Remove("socketedItems");
            raro["explicitMods"] = new[] { Item(@"{'description':'+80 to maximum Life','flags':{'fractured':true}}") };
            Exigir(ConversorAba.Texto(raro) == null, "modificador fraturado");
            raro.Remove("explicitMods");
            Exigir(ConversorAba.Texto(raro) == null, "implícito não substitui explícitos de um raro");

            var luvas = Item(@"{'name':'Toque de Cinzas','typeLine':'Luvas de Couro','identified':true,
                'rarity':'Rare','ilvl':77,'properties':[{'name':'Evasão','values':[['154',0]]}],
                'explicitMods':['+92 de vida máxima','+35% à resistência a dano de fogo','+32 de destreza']}");
            r = Ler(luvas);
            Exigir(r.Classe == "Gloves" && r.Destino == "Trade" &&
                Atributos.Extrair(r, ConversorAba.Texto(luvas)) != null, "raro com atributos em português");
            var arco = Item(@"{'frameType':1,'typeLine':'Flaming Iron Bow of Speed','baseType':'Iron Bow',
                'identified':true,'ilvl':74,'properties':[{'name':'Physical Damage','values':[['190-290',1]]},
                {'name':'Elemental Damage','values':[['10-30',4],['40-80',6]]},
                {'name':'Attacks per Second','values':[['1.7',1]]}],'explicitMods':['12% increased Attack Speed']}");
            r = Ler(arco);
            Exigir(r.Classe == "Bows" && r.Raridade == "Mágico" && r.Destino == "Trade" &&
                ConversorAba.Texto(arco).Contains("10-30 (fire), 40-80 (lightning)"), "arma com faixas de dano");

            var peitoral = Item(@"{'typeLine':'Iron Shell','extended':{'category':'armour','subcategories':['chest']},
                'identified':true,'ilvl':30,'rarity':'Normal','properties':[{'name':'Armour','values':[['100',0]]}],
                'sockets':[{'type':'rune'},{'type':'rune'}]}");
            r = Ler(peitoral);
            Exigir(r.Classe == "Body Armours" && r.Encaixes == 2 && r.Destino == "Salvage", "classe pela categoria");
            peitoral.Remove("properties");
            Exigir(ConversorAba.Texto(peitoral) == null, "não descartar uma armadura sem totais");
            foreach (var incompleto in new[] {
                null, new Objeto(), Item(@"{'text':'Rarity: Rare\nIron Ring\n--------\nUnidentified'}"),
                Item(@"{'rarity':'Normal','baseType':'Iron Boots','ilvl':30}"),
                Item(@"{'identified':true,'baseType':'Iron Boots','rarity':'Magic','ilvl':30}"),
                Item(@"{'identified':true,'typeLine':'Heavy Belt','rarity':'Unique','ilvl':80}"),
                Item(@"{'identified':true,'baseType':'Unknown','rarity':'Normal','ilvl':30}"),
                Item(@"{'frameType':5,'typeLine':'Exalted Orb','properties':[null]}"),
                Item(@"{'frameType':5,'typeLine':'Exalted Orb\nNote: PRIVADO'}") })
                Exigir(ConversorAba.Texto(incompleto) == null, "entrada insuficiente ou malformada");
        }
    }
}
