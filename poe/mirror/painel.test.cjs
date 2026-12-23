"use strict";

// Execute na raiz com node --test poe/mirror/painel.test.cjs.
// Testa as fórmulas publicadas no próprio HTML, sem carregar a interface ou o navegador.
const { test } = require("node:test");
const assert = require("node:assert/strict");
const { readFileSync } = require("node:fs");
const { join } = require("node:path");
const vm = require("node:vm");

const arquivo = join(__dirname, "painel.html");
const html = readFileSync(arquivo, "utf8");
const bloco = html.match(/<script\s+id=["']calculos["']\s*>([\s\S]*?)<\/script>/i);
assert.ok(bloco, "O painel precisa expor as fórmulas no bloco calculos.");
const contexto = vm.createContext({});
vm.runInContext(bloco[1], contexto, { filename: arquivo });
const { numero, patrimonio, projecao, agenda, lote, craft } = contexto;

const saldos = {
  mirror: 2140, cambio: 310, div: 300, ex: 1550, liquidos: 75,
  equipamento: 160, estoque: 80, desconto: 50, reserva: 30
};
const ritmo = { faltaCompra: 1790, horas: 10, taxa: 8, prazo: 12 };
const loteA = { minutos: 120, receita: 27, premio: 6, custo: 5 };
const loteB = { minutos: 150, receita: 39, premio: 18, custo: 9 };
const tentativa = { custo: 5, acerto: 15, erro: 2, chance: 20 };

test("aceita decimais brasileiros e rejeita valores incompletos ou ambíguos", () => {
  assert.equal(numero(" 21,4 "), 21.4);
  assert.equal(numero("0.25"), 0.25);
  assert.equal(numero("0"), 0);
  for (const texto of ["", " ", "2.140,00", "1.2.3", "7,", "-1", "1e9", "NaN", "Infinity", "5 div"]) {
    assert.ok(Number.isNaN(numero(texto)), JSON.stringify(texto));
  }
});

test("o patrimônio inclui a build e a reserva, o caixa livre preserva ambos", () => {
  const p = patrimonio(saldos);
  assert.equal(p.bruto, 380);
  assert.equal(p.estoqueLiquido, 40);
  assert.equal(p.total, 580);
  assert.equal(p.caixa, 350);
  assert.equal(p.pctTotal.toFixed(1), "27.1");
  assert.equal(p.pctCaixa.toFixed(1), "16.4");
  assert.equal(p.faltaTotal, 1560);
  assert.equal(p.faltaCompra, 1790);
});

test("o desconto afeta apenas o estoque, incluindo perda total de revenda", () => {
  for (const [desconto, total] of [[0, 620], [12.5, 610], [100, 540]]) {
    const p = patrimonio({ ...saldos, desconto });
    assert.equal(p.total, total);
    assert.equal(p.caixa, 350);
  }
});

test("reserva incompleta aumenta a falta para compra mesmo com patrimônio suficiente", () => {
  const p = patrimonio({ ...saldos, reserva: 400, equipamento: 2000 });
  assert.equal(p.faltaTotal, 0);
  assert.equal(p.caixa, 0);
  assert.equal(p.faltaReserva, 20);
  assert.equal(p.faltaCompra, 2160);
});

test("compra coberta mantém o percentual real acima de 100% e zera as faltas", () => {
  const p = patrimonio({ ...saldos, div: 2200 });
  assert.ok(p.pctCaixa > 100);
  assert.equal(p.faltaTotal, 0);
  assert.equal(p.faltaCompra, 0);
});

test("a projeção usa o caixa livre e separa ritmo atual de ritmo necessário", () => {
  const { faltaCompra } = patrimonio(saldos);
  const p = projecao({ ...ritmo, faltaCompra });
  assert.equal(p.horasRestantes, 223.75);
  assert.equal(p.semanas, 22.375);
  assert.equal(p.metaHora.toFixed(2), "14.92");
  for (const [horas, meta] of [[18, "9.91"], [3, "59.44"]]) {
    assert.equal(projecao({ ...ritmo, faltaCompra: 2140, horas }).metaHora.toFixed(2), meta);
  }
});

test("projeção indisponível é diferente de meta já alcançada", () => {
  const semTaxa = projecao({ ...ritmo, taxa: 0 });
  assert.equal(semTaxa.semanas, null);
  assert.equal(semTaxa.horasRestantes, null);
  assert.ok(semTaxa.metaHora > 0);
  const semTempo = projecao({ ...ritmo, horas: 0 });
  assert.equal(semTempo.semanas, null);
  assert.equal(semTempo.metaHora, null);
  assert.equal(semTempo.horasRestantes, 223.75);
  const atingida = projecao({ ...ritmo, horas: 0, taxa: 0, faltaCompra: 0 });
  assert.deepEqual({ ...atingida }, { horasRestantes: 0, semanas: 0, metaHora: 0 });
});

test("pausas incluem o tempo comercial, sem duplicar a quantidade de mapas", () => {
  const plano = { faltaCompra: 2140, prazo: 12, vezes: 5, janela: 6, ativo: 50, mapas: 15, cambio: 310 };
  const a = agenda(plano);
  assert.equal(a.ativas, 15);
  assert.equal(a.alvoAtivo.toFixed(2), "11.89");
  assert.equal(a.porSessao.toFixed(2), "35.67");
  assert.equal(a.porMapa.toFixed(2), "737.11");
  const b = agenda({ ...plano, ativo: 25 });
  assert.equal(b.porMapa, a.porMapa);
  assert.equal(b.alvoAtivo, 2 * a.alvoAtivo);
  assert.equal(agenda({ ...plano, faltaCompra: 0 }).porMapa, 0);
  for (const invalido of [{ vezes: 0 }, { ativo: 101 }, { mapas: 0 }, { janela: 25 }, { vezes: 29 }]) {
    assert.throws(() => agenda({ ...plano, ...invalido }), { name: "RangeError" });
  }
});

test("B supera A com o prêmio, mas A rende mais sem ele", () => {
  // A receita já contém o prêmio. Retirá-lo não altera o tempo nem os custos.
  assert.deepEqual({ ...lote(loteA) }, { lucro: 22, semPremio: 16, porHora: 11, porHoraSemPremio: 8 });
  assert.deepEqual({ ...lote(loteB) }, { lucro: 30, semPremio: 12, porHora: 12, porHoraSemPremio: 4.8 });
  const perda = lote({ minutos: 30, receita: 2, premio: 2, custo: 3 });
  assert.equal(perda.porHora, -2);
  assert.equal(perda.porHoraSemPremio, -6);
});

test("o EV desconta o custo completo e inclui a revenda no erro", () => {
  const r = craft(tentativa);
  assert.equal(r.equilibrio.toFixed(2), "23.08");
  assert.equal(r.ev, -0.4);
  assert.equal(craft({ ...tentativa, chance: 0 }).ev, -3);
  assert.equal(craft({ ...tentativa, chance: 100 }).ev, 10);
  assert.equal(craft({ ...tentativa, acerto: 14, chance: 25 }).ev, 0);
});

test("craft distingue preço fixo e equilíbrio impossível", () => {
  const fixo = craft({ ...tentativa, acerto: 2 });
  assert.equal(fixo.equilibrio, null);
  assert.equal(fixo.ev, -3);
  assert.ok(craft({ ...tentativa, custo: 16 }).equilibrio > 100);
  assert.equal(craft({ ...tentativa, custo: 2 }).equilibrio, 0);
});

test("recusa taxas nulas, percentuais inválidos e entradas inconsistentes", () => {
  // Os erros vêm do contexto de execução do HTML, que tem seu próprio RangeError.
  for (const [fn, base, alteracoes] of [
    [patrimonio, saldos, { mirror: 0, cambio: 0, desconto: 101, div: -1, ex: NaN, estoque: Infinity }],
    [projecao, ritmo, { horas: 169, prazo: 0, taxa: -1, faltaCompra: -1 }],
    [lote, loteA, { minutos: 0, premio: 28, custo: -1, receita: Infinity }],
    [craft, tentativa, { chance: 101, acerto: 1, custo: -1, erro: NaN }]
  ]) {
    for (const [campo, valor] of Object.entries(alteracoes)) {
      assert.throws(() => fn({ ...base, [campo]: valor }), { name: "RangeError" }, fn.name + "." + campo);
    }
  }
});
