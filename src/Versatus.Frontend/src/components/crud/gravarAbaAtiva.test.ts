import { describe, it, expect } from 'vitest';

// As abas do AppShell ficam montadas e só escondidas. Procurar o botão escondido do formulário
// (crud-submit-btn / crud-reset-btn) na página inteira acha o de outra aba aberta: o Gravar do
// Documento disparava a validação da Entidade aberta em outra aba. A busca tem de ser feita
// dentro da própria tela (CadastroBasePage, CadastroDialogo).
const fontes = import.meta.glob('../../**/*.{ts,tsx}', { query: '?raw', import: 'default', eager: true }) as Record<string, string>;

describe('Gravar/Desfazer só na aba ativa', () => {
  it('nenhum arquivo procura os botões do formulário com document.getElementById/querySelector', () => {
    const proibido = /document\.(getElementById\(\s*['"`]crud-|querySelector(All)?\(\s*['"`]#crud-)/;
    const culpados = Object.entries(fontes)
      .filter(([nome]) => !nome.endsWith('gravarAbaAtiva.test.ts'))
      .filter(([, texto]) => proibido.test(texto))
      .map(([nome]) => nome);
    expect(culpados).toEqual([]);
  });

  it('a CadastroBasePage procura o botão dentro da própria área do formulário', () => {
    const texto = fontes['./CadastroBasePage.tsx'] ?? fontes['../../components/crud/CadastroBasePage.tsx'];
    expect(texto).toBeDefined();
    expect(texto).toContain('areaForm.current?.querySelector');
  });
});
