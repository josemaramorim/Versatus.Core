import { describe, it, expect } from 'vitest';

// spec_front_responsivo — Fase 2 (RV-52): diálogos, abas, tabelas e barras de botões dos componentes comuns.
const fontes = import.meta.glob('../../**/*.tsx', { query: '?raw', import: 'default', eager: true }) as Record<string, string>;

/** Texto de cada abertura de tag `<Nome ...>`, respeitando chaves (para não parar no `=>` de um handler). */
function aberturas(texto: string, nome: string): string[] {
  const res: string[] = [];
  const re = new RegExp(`<${nome}(?=[\\s>])`, 'g');
  let m: RegExpExecArray | null;
  while ((m = re.exec(texto))) {
    let i = m.index + m[0].length;
    let chaves = 0;
    for (; i < texto.length; i++) {
      const c = texto[i];
      if (c === '{') chaves++;
      else if (c === '}') chaves--;
      else if (c === '>' && chaves === 0) break;
    }
    res.push(texto.slice(m.index, i + 1));
  }
  return res;
}

const de = (sufixo: string) => Object.entries(fontes).find(([n]) => n.endsWith(sufixo))?.[1] ?? '';

describe('front responsivo — componentes (Fase 2)', () => {
  it('nenhuma tela usa <Dialog> solto: só o DialogoResponsivo, que fica em tela cheia no celular', () => {
    const culpados = Object.entries(fontes)
      .filter(([nome]) => !nome.endsWith('/DialogoResponsivo.tsx'))
      .filter(([, texto]) => aberturas(texto, 'Dialog').length > 0)
      .map(([nome]) => nome);
    expect(culpados).toEqual([]);
  });

  it('busca no menu (spec_busca_menu BM-01/BM-02): diálogo responsivo, lupa e Ctrl+K ligados', () => {
    expect(de('/BuscaMenuDialog.tsx')).toContain('<DialogoResponsivo');
    const topo = de('/TopBar.tsx');
    expect(topo).toContain('<BuscaMenuDialog');
    expect(topo).toContain("e.key.toLowerCase() === 'k'");
    expect(topo).not.toContain('em breve');
    expect(topo).not.toContain('Em breve');
  });

  it('o DialogoResponsivo usa tela cheia abaixo de sm', () => {
    const texto = de('/DialogoResponsivo.tsx');
    expect(texto).toContain("breakpoints.down('sm')");
    expect(texto).toContain('fullScreen={telaCheia}');
  });

  it('toda barra de abas rola para o lado, com setas também no toque', () => {
    const semRolagem: string[] = [];
    for (const [nome, texto] of Object.entries(fontes)) {
      for (const tag of aberturas(texto, 'Tabs')) {
        if (!tag.includes('variant="scrollable"') || !tag.includes('allowScrollButtonsMobile')) semRolagem.push(nome);
      }
    }
    expect(semRolagem).toEqual([]);
  });

  it('nenhuma tabela corta o que passa da largura', () => {
    const culpados: string[] = [];
    for (const [nome, texto] of Object.entries(fontes)) {
      for (const tag of aberturas(texto, 'TableContainer')) {
        if (/overflow:\s*'hidden'/.test(tag)) culpados.push(nome);
      }
    }
    expect(culpados).toEqual([]);
  });

  it('as barras de botões do cadastro quebram linha', () => {
    expect(de('/CadastroBasePage.tsx')).toContain("flexWrap: 'wrap'");
    expect(de('/CrudModal.tsx')).toContain("flexWrap: 'wrap'");
  });
});
