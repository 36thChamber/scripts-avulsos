using System;

namespace Triagem
{
    // Exemplos fictícios com valores simples de verificar à mão. Não dependem
    // de arquivos de treino, rede ou de uma instalação do jogo.
    static class AtributosTests
    {
        static void Verificar(bool ok, string mensagem)
        {
            if (!ok) throw new Exception("Atributos: " + mensagem);
        }

        static Atributos Extrair(string texto, string modelo)
        {
            var a = Atributos.Extrair(Motor.Avaliar(texto, false), texto);
            Verificar(modelo == null ? a == null : a != null && a.Modelo == modelo,
                "esperava " + (modelo ?? "recusa") + " em " + texto);
            return a;
        }

        static void Valor(Atributos a, string chave, double valor)
        {
            double x;
            Verificar(a.Valores.TryGetValue(chave, out x) && Math.Abs(x - valor) < 0.0001, chave);
        }

        public static void Run()
        {
            const string botas = "Item Class: Boots\nRarity: Rare\nIce Steps\nLeather Boots\n--------\n" +
                "Quality: +20% (augmented)\nEvasion Rating: 360 (augmented)\n--------\n" +
                "Requires: Level 57, 37 Dex\n--------\nSockets: S\n--------\nItem Level: 77\n--------\n" +
                "{ Prefix Modifier \"Swift\" (Tier: 2) }\n30(25-30)% increased Movement Speed\n" +
                "90% increased Evasion Rating\n+74 to Evasion Rating\n+33% to Cold Resistance";
            var b = Extrair(botas, "boots_ev_only");
            Valor(b, "ev_norm", 300);
            Valor(b, "#% increased movement speed", 30);
            Valor(b, "#% to cold resistance", 33);
            Verificar(b.Ignorados == 0 && b.Valores.Count == 3, "evitar duplicação da evasão local");
            Extrair(botas.Replace("Evasion Rating:", "Unknown:"), null);
            Extrair(botas.Replace("Item Level: 77", "Level: 77"), null);
            Extrair(botas.Replace("Ice Steps\n", ""), null);
            Extrair(botas.Replace("Rare", "Magic"), null);
            Extrair(botas.Replace("Boots", "Jewels"), null);
            foreach (string fim in new[] { "Unidentified", "Sem Identificação", "Corrupted", "Fractured Item",
                "+10% to Cold Resistance (rune)", "Espelhado", "Profanado", "Forgemark", "Bloodmarked", "Santificado" })
                Extrair(botas + "\n" + fim, null);

            const string anel = "Classe do Item: Anéis\r\nRaridade: Raro\r\nLuz Distante\r\nAnel de Fogo\r\n--------\r\n" +
                "Nível do Item: 80\r\n--------\r\n{ Modificador Implícito }\r\n+15% à resistência a dano de fogo\r\n" +
                "--------\r\n+30(25-34)% à resistência a dano de fogo\r\n+91 de vida máxima\r\n" +
                "Adiciona de 6(4-7) a 24(20-28) de dano elétrico aos ataques\r\n+21 à Força e à Inteligência";
            var a = Extrair(anel, "ring");
            Valor(a, "#% to fire resistance", 45);
            Valor(a, "# to maximum life", 91);
            Valor(a, "adds # to # lightning damage to attacks", 15);
            Valor(a, "# to strength", 21);
            Valor(a, "# to intelligence", 21);
            Verificar(a.Ignorados == 0, "tradução do anel");
            Extrair(anel + "\nQualidade (Dano de Fogo): +10%", null);
            var c = Extrair(anel.Replace("Anéis", "Cintos") + "\nEspaços de Patuás: 2\nAtributo não reconhecido", "belt");
            Valor(c, "has # charm slots", 2);
            Verificar(c.Ignorados == 1, "contagem de linhas ignoradas");
            Valor(Extrair(anel.Replace("Anéis", "Amuletos") +
                "\n+3 ao nível de todas as habilidades de magia", "amulet"), "# to level of all spell skills", 3);
            var h = Extrair(anel.Replace("Anéis", "Peitorais") +
                "\nArmadura: 876\nEscudo de Energia: 212\n+40 de Espírito", "body_armour_ar_es_only");
            Valor(h, "ar_norm", 876);
            Valor(h, "es_norm", 212);
            Valor(h, "# to spirit", 40);
            Extrair(botas.Replace("Boots", "Gloves"), "gloves_ev_only");
            Extrair(botas.Replace("Boots", "Helmets"), "helmet_ev_only");

            const string arma = "Item Class: Quarterstaves\nRarity: Rare\nIce Storm\nBamboo Staff\n--------\n" +
                "Quality: +20%\nPhysical Damage: 120-240 (augmented)\nElemental Damage: 10-30 (fire), 5-15 (cold)\n" +
                "Attacks per Second: 1.5\nCritical Hit Chance: 10.5% (augmented)\n--------\nItem Level: 80\n--------\n" +
                "120% increased Physical Damage\n18% increased Attack Speed\nAdds 5 to 15 Cold Damage\n" +
                "+2.5% to Critical Hit Chance\n+3 to Level of all Melee Skills\nGain 7 Mana per Enemy Killed";
            var d = Extrair(arma, "quarterstaff");
            Valor(d, "dps_physical", 225);
            Valor(d, "dps_fire", 30);
            Valor(d, "dps_cold", 15);
            Valor(d, "dps_total", 270);
            Valor(d, "crit_chance", 10.5);
            Valor(d, "# to level of all melee skills", 3);
            Valor(d, "gain # mana per enemy killed", 7);
            Verificar(d.Ignorados == 0 && d.Valores.Count == 7, "evitar duplicação do dano direto");
            Extrair(arma.Replace("Critical Hit Chance:", "Crit:"), null);
            Extrair(arma.Replace(" (fire)", ""), null);
            Extrair(arma.Replace("Attacks per Second: 1.5", ""), null);
            var f = Extrair(arma.Replace("Quarterstaves", "Bestas").Replace("1.5", "1,5"), "crossbow");
            Valor(f, "dps_total", 270);

            const string varinha = "Item Class: Wands\nRarity: Rare\nCold Rain\nCarved Wand\n--------\n" +
                "Item Level: 80\n--------\nGrants Skill: Level 17 Mana Drain\n+3 to Level of all Lightning Spell Skills\n" +
                "78% increased Spell Damage\n+23% to Fire and Cold Resistances";
            var w = Extrair(varinha, "wand");
            Valor(w, "level # mana drain", 17);
            Valor(w, "# to level of all lightning spell skills", 3);
            Valor(w, "#% increased spell damage", 78);
            Valor(w, "#% to fire resistance", 23);
            Valor(w, "#% to cold resistance", 23);
        }
    }
}
