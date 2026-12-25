using System;
using System.IO;

namespace Triagem
{
    // Dados artificiais. Os testes exercitam o mesmo caminho da cópia ao preço
    // sem rede, sem arquivos de cache e sem consultar a área de transferência.
    static class CatalogoTests
    {
        const string Dados = @"[
            {""ApiId"":""exalted"",""CategoryApiId"":""currency"",""Text"":""Exalted Orb"",""CurrentPrice"":1},
            {""ApiId"":""divine"",""CategoryApiId"":""currency"",""Text"":""Divine Orb"",""CurrentPrice"":300},
            {""ApiId"":""scrap"",""CategoryApiId"":""currency"",""Text"":""Armourer's Scrap"",""CurrentPrice"":2.1},
            {""ApiId"":""artificers-shard"",""CategoryApiId"":""currency"",""Text"":""Artificer's Shard"",""CurrentPrice"":0.5},
            {""ApiId"":""zero"",""CategoryApiId"":""currency"",""Text"":""No Price"",""CurrentPrice"":0},
            {""ApiId"":""iron-rune"",""CategoryApiId"":""runes"",""Text"":""Iron Rune"",""CurrentPrice"":14},
            {""ApiId"":""uncut-skill-gem-20"",""CategoryApiId"":""uncutgems"",""Text"":""Uncut Skill Gem (Level 20)"",""CurrentPrice"":75},
            {""Name"":""Headhunter"",""Type"":""Heavy Belt"",""CategoryApiId"":""accessory"",""Text"":""Headhunter Heavy Belt"",""CurrentPrice"":24000},
            {""Name"":""Copy"",""Type"":""Ring"",""CategoryApiId"":""accessory"",""Text"":""Copy Ring"",""CurrentPrice"":1},
            {""Name"":""Copy"",""Type"":""Ring"",""CategoryApiId"":""accessory"",""Text"":""Copy Ring"",""CurrentPrice"":2}
        ]";

        static void Exigir(bool ok, string motivo)
        {
            if (!ok) throw new Exception("Catálogo: " + motivo);
        }

        static Cotacao Ler(Catalogo c, string texto, bool ouro = false)
        {
            var item = Motor.Avaliar(texto, ouro);
            Exigir(item != null, "exemplo de cópia inválido");
            return c.Consultar(item, texto);
        }

        internal static void Run()
        {
            foreach (string invalido in new[] { "{", "[]", "null", Dados.Replace("Price\":1}", "Price\":2}") }) {
                try { new Catalogo(invalido); }
                catch (InvalidDataException) { continue; }
                catch (ArgumentException) { continue; }
                catch (InvalidOperationException) { continue; }
                throw new Exception("Catálogo inválido aceito");
            }

            var c = new Catalogo(Dados);
            const string moeda = "Classe do Item: Moedas\nRaridade: Moeda\nOrbe Divino\n--------\nTamanho da Pilha: 3/10";
            var pilha = Ler(c, moeda);
            Exigir(c.DivineEx == 300 && pilha.ValorEx == 900 && pilha.Titulo.Contains("3 div") &&
                pilha.Detalhe.Contains("300 ex"), "pilha em português e conversão");
            Exigir(Ler(c, moeda.Replace("3/10", "12/10")) == null, "pilha impossível");
            Exigir(Ler(c, moeda.Replace("3/10", "0/10")) == null, "pilha vazia");
            Exigir(Ler(c, moeda + "\nTamanho da Pilha: 4/10") == null, "duas pilhas");
            Exigir(Ler(c, moeda.Replace("Orbe Divino", "No Price")) == null, "sem preço");
            Exigir(Ler(c, moeda.Replace("Orbe Divino", "Orbe Exaltado Maior")) == null, "variante ausente");
            Exigir(Ler(c, moeda.Replace("Raridade: Moeda", "Raridade: Raro")) == null, "nome de moeda em raro");
            Exigir(Ler(c, "Item Class: Stackable Currency\r\nRarity: Currency\r\nExalted Orb\r\n--------\r\nStack Size: 1,250/5,000").ValorEx == 1250,
                "separador de milhar");
            Exigir(Ler(c, "Classe do Item: Runas\nRaridade: Normal\nRuna de Ferro\n--------\nRequer: Nível 10").ValorEx == 14,
                "runa em português");
            const string gema = "Item Class: Skill Gems\nRarity: Gem\nUncut Skill Gem\n--------\nLevel: 20";
            Exigir(Ler(c, gema).ValorEx == 75 && Ler(c, gema.Replace("20", "19")) == null, "nível exato de gema");
            Exigir(Ler(c, gema + "\nLevel: 19") == null, "níveis conflitantes");
            var bruta = Motor.Avaliar(gema, false);
            Exigir(Mercado.Exibir(bruta, Ler(c, gema), false, 75).Destino == "Trade" &&
                Mercado.Exibir(bruta, Ler(c, gema), false, 76).Destino == "Guardar", "Gema cotada não é equipamento");

            const string unico = "Item Class: Belts\nRarity: Unique\nHeadhunter\nHeavy Belt\n--------\nItem Level: 80";
            Exigir(Ler(c, unico).ValorEx == 24000 && Ler(c, unico.Replace("Headhunter\nHeavy Belt", "Caça-cabeças\nCinto Pesado")).ValorEx == 24000,
                "único em inglês e português");
            Exigir(Ler(c, unico.Replace("Heavy Belt", "Other Belt")) == null, "base diferente");
            Exigir(Ler(c, unico.Replace("Headhunter\nHeavy Belt", "Copy\nRing")) == null, "versões ambíguas");
            var variante = new Catalogo(Dados.Replace("Price\":24000", "Price\":24000,\"Variant\":\"Special\""));
            Exigir(Ler(variante, unico) == null, "outra versão no catálogo");
            Exigir(Ler(c, unico.Replace("Unique", "Rare")) == null, "raro com nome de único");
            Exigir(Ler(c, unico.Replace("Unique", "Foil Unique")) == null, "metalizado");
            Exigir(Ler(c, unico + "\nCorrupted") == null && Ler(c, unico + "\nUnidentified") == null, "estados especiais");
            var barato = new Catalogo(Dados.Replace("Price\":24000", "Price\":25"));
            var cinto = Motor.Avaliar(unico, false);
            Exigir(Mercado.Exibir(cinto, Ler(barato, unico), false, 50).Destino == "NPC", "Único sem material abaixo do piso");
            string botas = unico.Replace("Belts", "Boots").Replace("Headhunter\nHeavy Belt", "Bright Step\nOld Boots") + "\nQuality: +10%";
            var sapatos = new Catalogo(Dados.Replace("Headhunter", "Bright Step").Replace("Heavy Belt", "Old Boots")
                .Replace("accessory", "armour").Replace("Price\":24000", "Price\":25"));
            Exigir(Mercado.Exibir(Motor.Avaliar(botas, false), Ler(sapatos, botas), false, 50).Destino == "Salvage",
                "Único com qualidade abaixo do piso");

            const string peito = "Item Class: Body Armours\nRarity: Normal\nSuperior Coat\n--------\nQuality: +10%\nSockets: S S\nItem Level: 25";
            var bancada = Ler(c, peito);
            Exigir(bancada.ValorEx == null && bancada.Titulo.Contains("5,2 ex"), "materiais separados da revenda");
            Exigir(Ler(c, peito, true).Titulo == bancada.Titulo, "bancada com prioridade de ouro");
            Exigir(Ler(c, peito.Replace("10%", "7%")).Titulo.Contains("3,1–5,2 ex"), "fração de qualidade");
            Exigir(Ler(c, peito.Replace("10%", "0%")).Titulo.Contains("1 ex"), "só encaixes");
            Exigir(Ler(c, peito.Replace("25", "83")) == null, "sem projeção da bancada para trade");
            Exigir(Ler(c, peito.Replace("Body Armours", "Staves")) == null, "material sem preço impede total parcial");
        }
    }
}
