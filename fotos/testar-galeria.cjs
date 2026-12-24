// Teste opcional de navegação no álbum gerado. Só abre arquivos locais.
const assert = require("node:assert/strict");
const path = require("node:path");
const { pathToFileURL } = require("node:url");
const { chromium } = require("playwright");

async function testar() {
  const [, , destino, capturas] = process.argv;
  if (!destino) throw new Error("Informe a pasta do álbum.");
  const navegador = await chromium.launch({ channel: process.env.CANAL || "chrome" });
  try {
    for (const width of [1366, 390]) {
      const pagina = await navegador.newPage({ viewport: { width, height: 900 } });
      await pagina.route(/^https?:/, rota => rota.abort());
      await pagina.goto(pathToFileURL(path.join(destino, "Seleção.html")).href);
      await pagina.locator('a[href="#rostos"]').click();
      const indice = pagina.locator("#rostos h2");
      await indice.waitFor();
      assert.ok((await indice.boundingBox()).y < 240);
      const primeiro = pagina.locator(".faces article").first();
      // O teste da navegação de ida e volta requer um álbum com ao menos um rosto.
      const codigo = await primeiro.getAttribute("id");
      await primeiro.locator("img").evaluate(img => img.decode());
      const largura = await pagina.locator("body").evaluate(el => el.scrollWidth);
      assert.ok(largura <= width, "A página excede a largura do dispositivo.");
      if (capturas) {
        await pagina.screenshot({ path: path.join(capturas, "indice-" + width + ".png") });
      }
      const link = primeiro.locator("a").first();
      const foto = await link.innerText();
      await link.click();
      const alvo = pagina.locator(".mark:target");
      await alvo.waitFor();
      assert.equal(await alvo.getAttribute("id"), foto + "-" + codigo);
      const cena = pagina.locator("article:visible .scene img");
      assert.equal(await cena.count(), 1);
      await cena.evaluate(img => img.decode());
      const caixa = await alvo.boundingBox();
      assert.ok(caixa.width > 0 && caixa.height > 0 && caixa.y < 900 && caixa.y >= 0);
      await alvo.click();
      assert.equal(await pagina.locator("article:target").getAttribute("id"), codigo);
      console.log("Navegação conferida em " + width + " px.");
      await pagina.close();
    }
  } finally {
    await navegador.close();
  }
}

testar().catch(erro => {
  console.error(erro);
  process.exitCode = 1;
});
