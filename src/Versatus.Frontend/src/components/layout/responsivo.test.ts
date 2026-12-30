import { describe, it, expect } from 'vitest';
import Folder from '@mui/icons-material/Folder';
import Apps from '@mui/icons-material/Apps';
import { modoMenu, telaEstreita } from '../../hooks/useResponsivo';
import { ICONES_MODULO, iconeModulo } from './iconesModulo';

// spec_front_responsivo — Fase 1 (FR-01..FR-06).

describe('modoMenu (FR-01, FR-04)', () => {
  it('celular e tablet em pé (abaixo de 900px): menu temporário', () => {
    expect(modoMenu(375)).toBe('temporario');
    expect(modoMenu(768)).toBe('temporario');
    expect(modoMenu(899)).toBe('temporario');
  });

  it('de 900 a 1199px: menu começa recolhido', () => {
    expect(modoMenu(900)).toBe('recolhido');
    expect(modoMenu(1024)).toBe('recolhido');
    expect(modoMenu(1199)).toBe('recolhido');
  });

  it('1200px ou mais: menu começa expandido', () => {
    expect(modoMenu(1200)).toBe('expandido');
    expect(modoMenu(1920)).toBe('expandido');
  });
});

describe('telaEstreita (FR-05)', () => {
  it('só abaixo de 600px', () => {
    expect(telaEstreita(375)).toBe(true);
    expect(telaEstreita(599)).toBe(true);
    expect(telaEstreita(600)).toBe(false);
  });
});

describe('ícones dos módulos (FR-06)', () => {
  // Nomes de GLOMODULO.IconeMui no banco de dev em 2026-12-29.
  const DO_BANCO = [
    'AccountBalance', 'AdminPanelSettings', 'Apartment', 'Article', 'BarChart', 'Build', 'Description',
    'DirectionsBus', 'DirectionsCar', 'Engineering', 'Factory', 'Gavel', 'Inventory2', 'LocalShipping',
    'ManageAccounts', 'MeetingRoom', 'Payment', 'People', 'PointOfSale', 'PrecisionManufacturing', 'Receipt',
    'ReceiptLong', 'Scale', 'School', 'ShoppingBag', 'ShoppingCart', 'Storefront', 'Warehouse',
  ];

  it('todo ícone do banco está na lista', () => {
    expect(DO_BANCO.filter((n) => !ICONES_MODULO[n])).toEqual([]);
    expect(Object.keys(ICONES_MODULO).sort()).toEqual([...DO_BANCO].sort());
  });

  it('nome desconhecido ou vazio usa o ícone padrão', () => {
    expect(iconeModulo('NaoExiste')).toBe(Folder);
    expect(iconeModulo(null)).toBe(Folder);
    expect(iconeModulo(undefined, Apps)).toBe(Apps);
    expect(iconeModulo('Payment')).toBe(ICONES_MODULO.Payment);
  });
});

const fontes = import.meta.glob('../../**/*.{ts,tsx}', { query: '?raw', import: 'default', eager: true }) as Record<string, string>;

describe('trava de fonte', () => {
  it('nenhum arquivo importa a biblioteca de ícones inteira (FR-06)', () => {
    const proibido = /import\s+\*\s+as\s+\w+\s+from\s+['"]@mui\/icons-material['"]/;
    const culpados = Object.entries(fontes)
      .filter(([nome]) => !nome.endsWith('responsivo.test.ts'))
      .filter(([, texto]) => proibido.test(texto))
      .map(([nome]) => nome);
    expect(culpados).toEqual([]);
  });

  it('o menu lateral usa o Drawer temporário abaixo de md e fecha ao escolher a rotina (FR-01, FR-03)', () => {
    const texto = Object.entries(fontes).find(([n]) => n.endsWith('/ContextualSidebar.tsx'))?.[1] ?? '';
    expect(texto).toContain('variant="temporary"');
    expect(texto).toContain('if (temporario) onFecharMovel?.()');
  });

  it('a barra de cima mostra o ☰ no modo temporário (FR-02)', () => {
    const texto = Object.entries(fontes).find(([n]) => n.endsWith('/TopBar.tsx'))?.[1] ?? '';
    expect(texto).toContain("modoMenu === 'temporario'");
    expect(texto).toContain('aria-label="Abrir menu"');
  });
});
