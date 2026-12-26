// Gera os PDFs dos manuais a partir dos .md em docs/ e das capturas em docs/manual/.
// Uso (na pasta e2e): node manual/gerar-pdf.mjs [diretoria|mesa|cola]   (sem argumento, gera os tres)
import { readFileSync, existsSync } from 'node:fs';
import { resolve, dirname } from 'node:path';
import { fileURLToPath } from 'node:url';
import { marked } from 'marked';
import { chromium } from '@playwright/test';

const aqui = dirname(fileURLToPath(import.meta.url));
const docs = resolve(aqui, '..', '..', 'docs');
const versao = readFileSync(resolve(aqui, '..', '..', 'VERSION'), 'utf8').trim();
const slug = t => t.toLowerCase().normalize('NFD').replace(/[\u0300-\u036f]/g, '').replace(/[^a-z0-9]+/g, '-').replace(/^-|-$/g, '');
const MANUAIS = {
  diretoria: { md: 'manual-diretoria.md', pdf: 'manual-diretoria.pdf', titulo: 'Manual da diretoria', sub: 'SisMaster — área de Gestão', rodape: 'Manual da diretoria' },
  mesa: { md: 'manual-mesa.md', pdf: 'manual-mesa.pdf', titulo: 'Manual da mesa e da arbitragem', sub: 'SisMaster — área de Árbitros (notebook, tablet e celular)', rodape: 'Manual da mesa e da arbitragem' },
  cola: { md: 'cola-de-quadra.md', pdf: 'cola-de-quadra.pdf', titulo: 'Cola de quadra', sub: '', rodape: 'Cola de quadra', simples: true },
};
const pedidos = process.argv[2] ? [process.argv[2]] : Object.keys(MANUAIS);
const navegador = await chromium.launch();
for (const chave of pedidos) {
  const cfg = MANUAIS[chave];
  if (!cfg) throw new Error('Manual desconhecido: ' + chave);
  await gerar(cfg);
}
await navegador.close();

async function gerar(cfg) {
const md = readFileSync(resolve(docs, cfg.md), 'utf8');
const renderer = new marked.Renderer();
const indice = [];
renderer.heading = ({ tokens, depth }) => {
  const texto = marked.Parser.parseInline(tokens);
  const id = slug(texto.replace(/<[^>]+>/g, ''));
  if (depth >= 2 && depth <= 3) indice.push({ depth, texto: texto.replace(/<[^>]+>/g, ''), id });
  return `<h${depth} id="${id}">${texto}</h${depth}>\n`;
};
renderer.image = ({ href, text }) => {
  const arquivo = resolve(docs, href);
  if (!existsSync(arquivo)) return `<p class="faltou">[imagem não encontrada: ${href}]</p>`;
  const b64 = readFileSync(arquivo).toString('base64');
  return `<img src="data:image/png;base64,${b64}" alt="${text}">`;
};
let corpo = marked.parse(md, { renderer, gfm: true });
// o primeiro h1 vira o título da capa
corpo = corpo.replace(/<h1[^>]*>.*?<\/h1>/, '');

const sumario = indice.filter(i => i.depth <= 2)
  .map(i => `<li class="n${i.depth}"><a href="#${i.id}">${i.texto}</a></li>`).join('\n');
const hoje = new Date().toLocaleDateString('pt-BR', { day: '2-digit', month: 'long', year: 'numeric' });

const html = `<!doctype html><html lang="pt-BR"><head><meta charset="utf-8"><style>
  @page { size: A4; margin: 18mm 16mm 20mm 16mm; }
  body { font: 10.5pt/1.5 'Segoe UI', Arial, sans-serif; color: #1f2933; }
  h1,h2,h3 { color: #12355b; line-height: 1.25; }
  h2 { font-size: 16pt; border-bottom: 2px solid #12355b; padding-bottom: 3px; margin-top: 26px; page-break-after: avoid; }
  h3 { font-size: 12.5pt; margin-top: 18px; page-break-after: avoid; }
  p, li { orphans: 3; widows: 3; }
  code { background: #eef2f6; padding: 0 3px; border-radius: 3px; font-size: 9.5pt; }
  img { display: block; max-width: 100%; max-height: 225mm; width: auto; object-fit: contain; margin: 10px auto 2px; border: 1px solid #c9d3de; border-radius: 4px; page-break-inside: avoid; }
  em:has(+ *) , p > em:only-child { display: block; text-align: center; color: #5b6b7b; font-size: 9pt; margin-bottom: 12px; }
  .capa { height: 235mm; display: flex; flex-direction: column; justify-content: center; page-break-after: always; }
  .capa h1 { font-size: 34pt; margin: 0 0 8px; }
  .capa .sub { font-size: 14pt; color: #5b6b7b; margin-bottom: 40px; }
  .capa .meta { color: #5b6b7b; }
  .sumario { page-break-after: always; }
  .sumario ul { list-style: none; padding: 0; } .sumario li { margin: 4px 0; } .sumario .n2 { margin-left: 0; font-weight: 600; }
  .sumario a { color: #12355b; text-decoration: none; }
  .faltou { color: #b00020; }
  h1.cola { font-size: 22pt; margin: 0 0 4px; }
  .cola { font-size: 10.8pt; line-height: 1.38; }
  .cola h2 { font-size: 13pt; margin: 10px 0 3px; }
  .cola ul, .cola ol { margin: 2px 0; padding-left: 18px; }
  .cola p { margin: 4px 0; }
</style></head><body>
${cfg.simples ? `<h1 class="cola">${cfg.titulo}</h1>` : `<section class="capa"><h1>${cfg.titulo}</h1><div class="sub">${cfg.sub}</div>
<div class="meta">Versão do sistema ${versao}<br>${hoje}</div></section>
<section class="sumario"><h2 style="margin-top:0">Sumário</h2><ul>${sumario}</ul></section>`}
${cfg.simples ? '<div class="cola">' + corpo + '</div>' : corpo}
</body></html>`;

const pagina = await navegador.newPage();
await pagina.setContent(html, { waitUntil: 'load' });
const saida = resolve(docs, cfg.pdf);
await pagina.pdf({
  path: saida, format: 'A4', printBackground: true, displayHeaderFooter: true,
  headerTemplate: '<div></div>',
  footerTemplate: '<div style="font-size:8px;width:100%;text-align:center;color:#777">' + cfg.rodape + ' — SisMaster ' + versao + ' — página <span class="pageNumber"></span> de <span class="totalPages"></span></div>',
  margin: { top: '18mm', bottom: '20mm', left: '16mm', right: '16mm' },
});
await pagina.close();
console.log('PDF gerado em', saida);
}
