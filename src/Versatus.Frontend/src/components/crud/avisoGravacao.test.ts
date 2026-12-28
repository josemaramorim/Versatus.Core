import { describe, it, expect } from 'vitest';

// Trava: todo cadastro avisa o resultado do Salvar (sucesso, erro do servidor ou validação da tela),
// no formulário e na lista. Os testes leem o código-fonte porque o front não tem ambiente de renderização.
const fontes = import.meta.glob(['./CadastroBasePage.tsx', '../../hooks/useCrudListState.ts'], {
  query: '?raw',
  import: 'default',
  eager: true,
}) as Record<string, string>;

const pagina = fontes['./CadastroBasePage.tsx'];
const estado = fontes['../../hooks/useCrudListState.ts'];

describe('Aviso de gravação nos cadastros', () => {
  it('o aviso aparece no formulário e na lista', () => {
    const blocoForm = pagina.slice(pagina.indexOf("modalMode === 'insert' || modalMode === 'edit'"));
    const retornoForm = blocoForm.slice(0, blocoForm.indexOf('</BaseCadastro>'));
    expect(retornoForm).toContain('{avisoGravacao}');
    expect(pagina.split('{avisoGravacao}').length - 1).toBe(2);
  });

  it('gravação bem-sucedida avisa o sucesso', () => {
    const aposGravar = estado.slice(estado.indexOf("setModalMode('none');"));
    expect(aposGravar.slice(0, aposGravar.indexOf('} catch'))).toContain('options?.onSuccess?.(MSG_GRAVADO)');
  });

  it('Salvar recusado pela validação da tela avisa o usuário', () => {
    expect(pagina).toContain('onSalvar={salvar}');
    expect(pagina).toContain("showToast(MSG_VALIDACAO_TELA, 'warning')");
    // o onSave do formulário cancela o aviso de validação
    const wrapper = pagina.slice(pagina.indexOf('const handleSaveWrapper'));
    expect(wrapper.slice(0, 200)).toContain('window.clearTimeout(aguardandoSalvar.current)');
  });
});
