using System;

namespace Triagem
{
    // Dados fictícios nos dois idiomas. O teste não toca na área de transferência,
    // na rede ou no cliente e usa a mesma API que a janela e o aviso no jogo.
    static class MotorTests
    {
        static void Exigir(bool ok, string mensagem)
        {
            if (!ok) throw new Exception("Motor: " + mensagem);
        }

        static Resultado Esperar(string destino, string texto, bool ouro = false)
        {
            Resultado r = Motor.Avaliar(texto, ouro);
            Exigir(r != null && r.Destino == destino,
                "esperava " + destino + ", recebi " + (r == null ? "null" : r.Destino + " " + r.Resumo) + "\n" + texto);
            Exigir(r.Motivos.Count >= 1 && r.Motivos.Count <= 4 &&
                !String.IsNullOrWhiteSpace(r.Acao) && r.Resumo.Length <= 95, "explicação incompleta");
            return r;
        }

        public static void Run()
        {
            const string luvas = "Item Class: Gloves\nRarity: Normal\nWorn Gloves\n--------\nItem Level: 20";
            const string botas = "Classe do Item: Botas\r\nRaridade: Mágico\r\nBotas de Brasa\r\n--------\r\n" +
                "Requer: Nível 54, 20 Des\r\n--------\r\nNível do Item: 71\r\n--------\r\n" +
                "{ Modificador de Prefixo \"Ligeiro\" (Nível: 2) }\r\nVelocidade de movimento aumentada em 30%\r\n" +
                "{ Modificador de Sufixo \"de Brasa\" (Nível: 3) }\r\n+35(31-37)% à resistência a dano de fogo";
            const string peito = "Item Class: Body Armours\nRarity: Normal\nSuperior Old Coat\n--------\n" +
                "Quality: +10% (augmented)\nArmour: 77\n--------\nSockets: S S \n--------\nItem Level: 22";
            const string raro = "Item Class: Helmets\nRarity: Rare\nPale Veil\nIron Cap\n--------\n" +
                "Energy Shield: 51 (augmented)\n--------\nItem Level: 73\n--------\n";
            const string arma = "Classe do Item: Bastões\nRaridade: Raro\nChama Livre\nBastão\n--------\n" +
                "Dano Físico: 200-400 (aumentado)\nDano Elétrico: 10-90\nAtaques por Segundo: 1,50\n" +
                "--------\nNível do Item: 80\n--------\n80% increased Physical Damage";

            foreach (var s in new[] { null, "", "chat", "Rarity: Normal\ntext", new string('x', 20000),
                luvas + "\n" + peito, luvas + "\n\ud800", luvas + "\n" + new string('x', 555) })
                Exigir(Motor.Avaliar(s, false) == null, "texto inválido deve ser rejeitado");

            Esperar("NPC", luvas);
            Esperar("Revisar", luvas.Replace("Item Class: Gloves\n", ""));
            Esperar("NPC", "Rarity: Normal\nWorn Gloves\nGloves\n--------\nItem Level: 20");
            Esperar("Trade", "Rarity: Rare\nPale Veil\nIron Cap\nHelmets\n--------\nItem Level: 73\n" +
                "--------\n+100 to maximum Life\n+30% to Lightning Resistance");
            Esperar("NPC", luvas + "\n--------\nRequires: Level 19, 27 Str, 15 (unmet) Dex");
            Esperar("NPC", luvas + "\n--------\nRequirements:\nLevel: 12\nStr: 77\nInt: 65");
            Esperar("NPC", luvas + "\n--------\nRequisitos:\nNível: 15\nForça: 70\nDes: 35\nInt: 55");
            var isolado = Esperar("Revisar", raro + "+30% to Fire Resistance");
            Exigir(isolado.Motivos.Exists(m => !isolado.Resumo.Contains(m)), "motivo fora do resumo");
            var p = Esperar("Salvage", peito);
            Exigir(p.Qualidade == 10 && p.Encaixes == 2 && p.Resumo.Contains("2 × Armourer") &&
                p.Resumo.Contains("2 × Artificer"), "retorno combinado da bancada");
            Esperar("NPC", peito, true);
            Exigir(Esperar("Salvage", peito.Replace("10%", "4%")).Resumo.Contains("0–1"), "sobra sem garantia");
            Esperar("Salvage", luvas + "\nEncaixes: S");
            Esperar("Salvage", luvas.Replace("Gloves", "Wands") + "\nQuality: +5%");
            Esperar("Revisar", peito.Replace("S S", "S ?"));
            Esperar("Revisar", peito.Replace("+10%", "?"));
            Esperar("Revisar", peito.Replace("Armour: 77", "Armour: ?"));
            Esperar("Revisar", peito + "\nArmour: 20");
            Esperar("Revisar", peito.Replace("22", "9999999999999999"));
            Esperar("Revisar", raro + "+17 to maximum Life\n{ Prefix Modifier \"???\" (Tier: 1) }");
            Esperar("Revisar", raro + "{ Prefix Modifier \"Abc\" (Tier: 1) }\n+17 to maximum Life");
            Esperar("Revisar", raro + "+17 to maximum Life\n{ Suffix Modifier \"Uvw\" (Tier: 5) }");
            Esperar("Revisar", raro + "+17 to maximum Life\nUnknown modifier");
            Esperar("Revisar", raro + "+17 to maximum Life", true);
            Esperar("Revisar", raro + "Requires: Level 88");
            Esperar("Revisar", luvas.Replace("Item Level", "Level"));
            Esperar("Revisar", luvas.Replace("Gloves", "Other"));
            Esperar("Revisar", luvas.Replace("Normal", "New rarity"));
            Esperar("Revisar", luvas.Replace("Gloves", "Waystones"));
            Esperar("Revisar", luvas.Replace("Gloves", "Jewels"));
            Esperar("Revisar", luvas.Replace("Gloves", "Gemas").Replace("Normal", "Gema"));
            Esperar("Revisar", luvas.Replace("Gloves", "Cintos") + "\nEspaços de Patuás: 3");
            Esperar("Revisar", luvas.Replace("Gloves", "Rings") + "\nQuality (Fire Modifiers): +5%");

            foreach (var trava in new[] { "Unidentified (Tier 2)", "Sem Identificação (Nível 2)", "Corrupted",
                "Espelhado", "Não Modificável", "Item Rompido", "{ Desecrated Prefix Modifier }", "Santificado",
                "Forgemark", "Bloodmarked by the Forge", "+26% to Fire Resistance (rune)", "Socket-Bound" })
                Esperar("Revisar", peito + "\n--------\n" + trava, true);
            Esperar("Revisar", botas + "\nCorrompido", true);
            Esperar("Trade", peito.Replace("+10%", "+23%"), true);
            Esperar("Trade", peito.Replace("S S", "S S S"), true);

            var b = Esperar("Trade", "\ufeff" + botas, true);
            Exigir(b.Classe == "Botas" && b.Nome == "Botas de Brasa" && b.Raridade == "Mágico" && b.Nivel == 71 &&
                b.Resumo.Contains("30%") && b.Resumo.Contains("35%") && !b.Resumo.Contains("37%"), "cópia avançada PT");
            Esperar("Trade", botas.Replace("fogo", "frio"));
            Esperar("Trade", botas.Replace("de fogo", "elétrico"));
            Esperar("Trade", botas.Replace("de fogo", "de caos"));
            Esperar("Revisar", botas.Replace("35(31-37)", "19(15-35)"));
            var fraco = Esperar("NPC", raro + "+12 to maximum Life\n+5% to Fire Resistance\n+8 to Dexterity");
            Exigir(fraco.Nome == "Pale Veil" && fraco.Base == "Iron Cap", "nome e base do raro");
            Esperar("Trade", raro + "+90(75-99) to maximum Life\n+32% to Cold Resistance");
            Esperar("Trade", raro + "+80 de vida máxima\n+30 à Destreza");
            Esperar("Trade", raro.Replace("Helmets", "Wands") + "70% increased Spell Damage\n15% increased Cast Speed");
            Esperar("Trade", raro.Replace("Helmets", "Anéis") + "Adiciona de 5 a 40 de dano elétrico aos ataques\n+25% à resistência a fogo");
            Esperar("Trade", raro.Replace("Helmets", "Gloves") + "+2 to Level of all Projectile Skills");
            Esperar("Trade", raro.Replace("Helmets", "Focos") + "+1 ao nível de todas as habilidades de magia");
            Esperar("Trade", raro.Replace("Helmets", "Peitorais") + "+40 de Espírito");
            Esperar("Trade", raro.Replace("51", "320") + "+8 to Dexterity");
            Esperar("Trade", luvas.Replace("20", "83"));
            Esperar("Trade", luvas.Replace("Normal", "Unique").Replace("Worn Gloves", "Ice Dawn\nWorn Gloves"));
            Esperar("Trade", "Item Class: Stackable Currency\nRarity: Currency\nExalted Orb\n--------\nStack Size: 3/20");
            Esperar("Trade", "Item Class: Stackable Currency\nRarity: Currency\nTest Catalyst\n--------\nStack Size: 1/10");
            Esperar("Revisar", "Classe do Item: Itens de Missão\nRaridade: Missão\nChave\n--------\nAto 2");
            Exigir(Esperar("Trade", arma).Resumo.Contains("525 DPS"), "DPS com média e APS decimais sem duplicar mods");
            Esperar("Revisar", arma.Replace("1,50", "1.20"));
            Esperar("Revisar", arma.Replace("1,50", "?"));
        }
    }
}
