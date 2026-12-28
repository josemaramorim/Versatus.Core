import { describe, it, expect, vi, afterEach } from 'vitest';
import { persistirCadastro } from './persistirCadastro';

const config: any = {
  beforeSave: (r: any) => r,
  getRecordId: (r: any) => r?.id,
  getApiEndpoint: () => '/api/x',
  mapFormToBackend: (r: any) => r,
  mapBackendToForm: (d: any) => d,
  getConfirmacaoAposErro: () => null,
  getTitulo: () => 'X',
  getAvisoAposGravar: (d: any) => d?.aviso ?? null,
};

afterEach(() => vi.unstubAllGlobals());

describe('persistirCadastro — aviso depois de gravar', () => {
  it('mostra o aviso do servidor e devolve sucesso', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => new Response(JSON.stringify({ id: 5, aviso: 'Atenção' }), { status: 200 })));
    const avisar = vi.fn();
    const r = await persistirCadastro(config, 'insert', { id: 0 }, () => true, avisar);
    expect(r.ok).toBe(true);
    expect(avisar).toHaveBeenCalledWith('Atenção');
  });

  it('sem aviso, não mostra nada', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => new Response(JSON.stringify({ id: 5 }), { status: 200 })));
    const avisar = vi.fn();
    await persistirCadastro(config, 'insert', { id: 0 }, () => true, avisar);
    expect(avisar).not.toHaveBeenCalled();
  });
});
