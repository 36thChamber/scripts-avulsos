using System;

namespace Triagem
{
    // Casos fictícios para a contagem isolada, sem depender de destinos,
    // cotações ou regras de negócio do motor.
    internal static class AfixosTests
    {
        static void Exigir(bool ok, string caso)
        {
            if (!ok) throw new Exception("Afixos: " + caso);
        }

        static Resultado Item(string grau = "Raro", string classe = "Botas", int nivel = 83)
        {
            return new Resultado { Categoria = Categoria.Equipamento, Raridade = grau, Classe = classe, Nivel = nivel };
        }

        static Afixos Ler(string corpo, string grau = "Raro", string classe = "Botas")
        {
            string texto = "Classe do Item: " + classe + "\r\nRaridade: " + grau +
                "\r\nPassos do Vale\r\n--------\r\nRequer: Nível 75, 10 Des\r\n--------\r\n" +
                "Nível do Item: 83\r\n--------\r\n" + corpo;
            return Afixos.Ler(Item(grau, classe), texto);
        }

        static void Vagas(Afixos a, int p, int s, bool estimado = false)
        {
            Exigir(a != null && !a.Incerto && a.Aberto == (p+s > 0) && a.Estimado == estimado &&
                a.Prefixos == p && a.Sufixos == s && !String.IsNullOrWhiteSpace(a.Resumo),
                "esperava " + p + " prefixos e " + s + " sufixos livres, recebi " + (a == null ? "null" : a.Resumo));
        }

        internal static void Run()
        {
            const string mods = "30% increased Movement Speed\n+89 to maximum Life\n" +
                "+20% to Fire Resistance\n+29% to Cold Resistance\n+30 to Dexterity";
            const string extra = "\n+75 to maximum Mana";
            const string aberto = "{ Prefix Modifier \"Light\" (Tier: 2) — Speed }\n30% increased Movement Speed\n" +
                "{ Prefix Modifier \"Combined\" (Tier: 3) }\n+22(20-30) to Evasion Rating\n+52(45-55) to maximum Life\n" +
                "{ Suffix Modifier \"of Dust\" }\n+12 to Dexterity\n" +
                "{ Suffix Modifier \"of Ash\" }\n+21% to Fire Resistance\n" +
                "{ Crafted Suffix Modifier \"of Frost\" }\n+25% to Cold Resistance";
            const string cheio = aberto + "\n{ Prefix Modifier }\n+30 to maximum Mana";

            Exigir(Afixos.Ler(Item(nivel: 82), "Item Level: 82\n" + mods) == null, "excluir ilvl 82");
            Exigir(Afixos.Ler(Item("Único"), mods) == null && Afixos.Ler(Item("Moeda"), mods) == null,
                "excluir únicos e moedas");
            Exigir(Afixos.Ler(Item("Mágico", "Patuás"), mods) == null &&
                Afixos.Ler(Item("Normal", "Life Flasks"), mods) == null, "excluir frascos e patuás");
            var especial = Item();
            especial.Categoria = Categoria.Outra;
            Exigir(Afixos.Ler(especial, mods) == null, "excluir estados protegidos pelo motor");
            var normal = Ler("", "Normal");
            Exigir(normal.Aberto && !normal.Estimado && !normal.Incerto && normal.Prefixos == null &&
                normal.Sufixos == null && normal.Resumo == "Base normal para craft", "base sem contagem fictícia");

            // O bônus híbrido acrescenta duas linhas e ocupa um prefixo só.
            var hibrido = Afixos.Ler(Item(classe: "Boots", nivel: 85),
                "Item Level: 85\n--------\n{ Implicit Modifier — Speed }\n5% increased Movement Speed\n" +
                "--------\nGrants Skill: Level 14 Test\n--------\n" + aberto + "\n--------\nNote: ~price 5 ex");
            Vagas(hibrido, 1, 0);
            Exigir(hibrido.Resumo == "1 prefixo livre", "singular");
            Vagas(Ler(cheio), 0, 0);
            const string pt = "{ Modificador de Prefixo \"Ligeiro\" (Nível: 1) }\nVelocidade de movimento aumentada em 35%";
            const string pt2 = "\n{ Modificador de Sufixo \"de Brasa\" }\n+30(28-33)% à resistência a dano de fogo";
            Vagas(Ler(pt, "Mágico"), 0, 1);
            Vagas(Ler(pt + pt2, "Mágico"), 0, 0);
            Vagas(Ler(pt + pt2), 2, 2);

            // Alterar o limite da base é independente de ocupar um prefixo.
            Vagas(Ler("{ Modificador Implícito }\n-1 modificador de prefixo permitido\n" +
                "+2 modificadores de sufixo permitidos\n--------\n" + aberto, "Raro", "Amuletos"), 0, 2);
            Vagas(Ler("+1 Prefix Modifier allowed (implicit)\n-2 Suffix Modifiers allowed (implicit)\n" +
                "--------\n+30 to maximum Life\n+20 to Strength", "Raro", "Rings"), 3, 0, true);

            Vagas(Ler(mods), 1, 0, true);
            Vagas(Ler("+12% to Chaos Resistance (implicit)\n" + mods + extra), 0, 0, true);
            Vagas(Ler("Velocidade de movimento aumentada em 30%\n+92 de vida máxima\n" +
                "+81 de mana máximo\n+37% à resistência a dano elétrico\n+21 à Força"), 0, 1, true);
            Vagas(Ler("+30% to Cold Resistance", "Mágico"), 1, 0, true);
            Vagas(Ler("15% increased Movement Speed\n+12 to Intelligence", "Mágico"), 0, 0, true);
            var parcial = Ler("40% increased Spell Damage\n+22 to Intelligence\n+33 to maximum Mana", "Raro", "Wands");
            Exigir(parcial.Estimado && parcial.Aberto && !parcial.Incerto &&
                parcial.Prefixos == null && parcial.Sufixos == null, "espaço provável sem afirmar o lado");

            foreach (string corpo in new[] {
                "", "Requires: Level 83", "{ Modificador Implícito }\n+32 de vida máxima",
                "{ Prefix Modifier }\n--------\n" + aberto, "{ Suffix Modifier", aberto + "\n{ Suffix Modifier }",
                mods + "\n+13% to Lightning Resistance", mods + "\n20% increased Armour",
                mods + extra + "\n+50 to Evasion Rating", cheio + "\n{ Prefix Modifier }\n+10 to Armour",
                "+2 Prefix Modifiers allowed (implicit)\n-5 Suffix Modifiers allowed (implicit)\n" + aberto,
                "+3 Suffix Modifiers allowed (implicit)\n" + aberto,
                "-1 Prefix Modifier allowed (implicit)\n+1 Prefix Modifier allowed (implicit)\n" + aberto,
                "+1 modificador de sufixo permitido (implícito)\n+1 modificador de sufixo permitido (implícito)\n" + aberto,
                mods + "\n{ Modificador de Prefixo }\n+9 de mana máximo", mods + "\n+14 to maximum Life" })
            {
                var a = Ler(corpo);
                Exigir(a.Incerto && !a.Aberto && a.Prefixos == null && a.Sufixos == null,
                    "proteger a cópia contraditória ou incompleta " + corpo);
            }
        }
    }
}
