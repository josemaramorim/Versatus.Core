# Spec — Front responsivo (celular, tablet e computador)

> **Versão:** 1.0 — aprovada pelo usuário em 2026-12-29 ("pode seguir com as suas sugestões", sobre a análise de
> responsividade do front).
> **Escopo:** só o front (`src/Versatus.Frontend`). Não muda regra de negócio, API nem banco.

## 1. Diagnóstico (análise de 2026-12-29)

| Aparelho | Situação | Motivo principal |
|---|---|---|
| Computador (≥ 1200px) | Atende | O layout foi pensado para essa tela |
| Tablet (600–1199px) | Atende com aperto | Menu fixo de 270px; grades passam da largura da tela |
| Celular (< 600px) | Não atende | Menu fixo, sem botão para esconder; barra de cima espremida |

Outros pontos: nenhum uso de `useMediaQuery`; diálogos nunca em tela cheia; a CrudTable corta o que passa da
largura (`overflow: hidden`); só 4 das 10 abas internas rolam; o arquivo principal tem 4,3 MB porque
`import * as MuiIcons` traz todos os ícones da biblioteca.

## 2. Decisões

- **FR-D1 — framework:** fica React + MUI. Tudo é feito com os recursos do próprio MUI (breakpoints, `useMediaQuery`,
  variantes do `Drawer`, `fullScreen` do `Dialog`), sem biblioteca nova.
- **FR-D2 — faixas:** as do MUI. Celular e tablet em pé: abaixo de `md` (900px). Tablet deitado e notebook pequeno:
  de `md` a `lg` (900–1199px). Computador: `lg` (1200px) ou mais.
- **FR-D3 — alcance no celular:** o sistema abre e navega em qualquer aparelho e tudo é usável no tablet. Os
  formulários densos do legado (Documento, Entidade, Lançamento manual) não são redesenhados para o celular agora;
  usos de celular específicos (consultas, aprovações, saldo) entram na Fase 3, um a um, com spec própria.

## 3. Fases

### Fase 1 — estrutura e menu (tarefa `feat/front-responsivo-shell`)

| Id | Regra |
|---|---|
| FR-01 | Abaixo de `md`, o menu lateral fica escondido e abre por cima do conteúdo (Drawer temporário), sempre expandido. |
| FR-02 | Abaixo de `md`, a barra de cima mostra o botão ☰, que abre o menu. |
| FR-03 | No menu temporário, escolher uma rotina abre a aba e fecha o menu; tocar fora também fecha. |
| FR-04 | Entre `md` e `lg`, o menu começa recolhido (88px); acima de `lg`, começa expandido. O botão `<`/`>` continua. |
| FR-05 | Abaixo de `sm` (600px), os botões Módulo e Favoritos mostram só o ícone; tema, busca e notificações vão para um menu "⋮". |
| FR-06 | Os ícones do módulo vêm de uma lista explícita (`iconesModulo.ts`) com os 28 nomes de `GLOMODULO.IconeMui` do banco; nome fora da lista usa o ícone padrão. Proibido `import * as` de `@mui/icons-material`. |

### Fase 2 — componentes comuns (tarefa `feat/front-responsivo-componentes`, RV-52)

- CrudModal e demais diálogos em tela cheia abaixo de `sm`.
- CrudTable e CadastroDinamico com rolagem horizontal (`overflowX: auto`).
- Todas as `Tabs` internas com `variant="scrollable"` e `allowScrollButtonsMobile`.
- Barras de botões com quebra de linha.
- Trava (teste de fonte) que reprova `Tabs` sem `scrollable` e `Dialog` sem `fullScreen` responsivo nos componentes comuns.

Como ficou: todo diálogo usa `components/common/DialogoResponsivo.tsx` (o `Dialog` do MUI com `fullScreen` abaixo
de `sm`); a trava `responsivoComponentes.test.ts` reprova `<Dialog` solto, `Tabs` sem `variant="scrollable"` e
`allowScrollButtonsMobile`, e `TableContainer` com `overflow: 'hidden'`.

### Fase 3 — telas densas e usos de celular

- Uma tarefa por tela (FDocumento, FEntidade, FMovimentoCaixaBanco, consultas), com spec própria e aprovação.

## 4. Testes

- Funções puras com teste no Vitest (o projeto não tem DOM nos testes): `modoMenu(largura)` (FR-01, FR-04) e
  `iconeModulo(nome)` (FR-06).
- Trava de fonte: nenhum arquivo faz `import * as ... from '@mui/icons-material'`.
- Conferência manual no navegador em 375, 768 e 1280px.

## 5. Registro

Os itens da Fase 2 e da Fase 3 ficam na lista RV do `specs/modulos/MOD-05/tasks.md` (RV-52 e RV-53) até virarem tarefa.
