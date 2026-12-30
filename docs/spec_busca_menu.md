# Spec — Busca no menu

> **Versão:** 1.0 — aprovada pelo usuário em 2026-12-30 (BM-D1..BM-D4 como propostas)
> **Escopo:** só o front (`src/Versatus.Frontend`). Não muda regra de negócio, API nem banco.
> **Origem:** pedido do usuário em 2026-12-30 ("temos muitos itens no menu, seria bom se tivéssemos uma busca").

## 1. Situação atual

- A barra de cima já tem um botão de lupa com a dica "Busca (⌘K — Em breve)", sem ação. No celular, ele aparece no
  menu "⋮" como "Busca (em breve)" (`TopBar.tsx`).
- O front já recebe, no login, a árvore de menus de **todos** os módulos (`GET /api/menu/arvore`, guardada no
  `MenuContext`): módulo → menus → submenus → rotinas, cada rotina com `nome` e `rotaCompleta`.
- Abrir uma rotina pelo menu lateral ou pelos Favoritos chama `abrirAba({ titulo, rota })`.
- O caminho "Módulo › Menu › Rotina" já é montado pelo `caminhoRotina.ts` (spec de navegação/breadcrumb), com a
  normalização sem acento e sem diferenciar maiúsculas (`normalizar`) e o `formatarRotulo` dos nomes em caixa alta.
- O legado (Windows Forms) não tem busca de rotinas no menu: é uma funcionalidade nova do sistema web.

## 2. Comportamento

| Id | Regra |
|---|---|
| BM-01 | A busca abre pelo botão de lupa da barra de cima, pelo item "Buscar rotina" do menu "⋮" (celular) e pelo atalho **Ctrl+K** (⌘K no Mac), de qualquer tela. A dica da lupa passa a ser "Buscar rotina (Ctrl+K)". |
| BM-02 | Abre um diálogo com um campo de texto já com o foco. No celular (abaixo de 600px), o diálogo ocupa a tela inteira (`DialogoResponsivo`). Esc ou clicar fora fecha. |
| BM-03 | Procura no **nome da rotina** e no **caminho** (módulo e menus), em todas as rotinas da árvore já carregada, de todos os módulos. Não chama a API. |
| BM-04 | A comparação ignora acento e maiúsculas, e cada palavra digitada precisa aparecer em algum lugar do nome ou do caminho, em qualquer ordem: "cond pag" acha "Condição de pagamento"; "global cidade" acha "Cidade" do Acesso Global. |
| BM-05 | Ordem dos resultados: primeiro as rotinas cujo nome começa com o texto digitado, depois as que têm o texto no nome, depois as que só batem pelo caminho; dentro de cada grupo, ordem alfabética do nome. Mostra no máximo 50 resultados. |
| BM-06 | Cada resultado mostra o nome da rotina (com `formatarRotulo`) e, abaixo, o caminho "Módulo › Menu › Submenu", na cor do módulo. A mesma rotina em dois menus aparece uma vez por caminho. |
| BM-07 | Seta para cima/baixo move a seleção; Enter ou clique abre a rotina com `abrirAba({ titulo, rota })`, como o menu lateral, e fecha o diálogo. Se a rotina for de outro módulo, o módulo ativo passa a ser o dela (`setModuloAtivo`), para o menu lateral acompanhar. |
| BM-08 | Sem texto digitado, o diálogo mostra os Favoritos do usuário, com o mesmo visual dos resultados. Sem favoritos, mostra a dica "Digite parte do nome da rotina". |
| BM-09 | Sem resultado: "Nenhuma rotina encontrada para "{texto}"." |
| BM-10 | Enquanto a árvore do menu está carregando, o diálogo mostra "Carregando menu…". |

## 3. Decisões para aprovação

- **BM-D1 — onde procurar:** só no que o front já tem (a árvore do menu), sem endpoint novo. A busca mostra
  exatamente as rotinas que o menu lateral mostra. Hoje a árvore não é filtrada por permissão do usuário; quando
  for, a busca passa a respeitar o mesmo filtro sem mudança.
- **BM-D2 — atalho:** Ctrl+K, o mesmo que a dica já anuncia. Ele substitui o atalho do navegador para a barra de
  busca dele só dentro do sistema.
- **BM-D3 — sem biblioteca nova:** diálogo (`DialogoResponsivo`), campo e lista do MUI. A lógica de busca fica num
  arquivo próprio, sem React (`buscaMenu.ts`), testada à parte.
- **BM-D4 — rotinas ainda não migradas:** aparecem, como no menu lateral; ao abrir, mostram a mesma tela de
  "em migração" que o menu mostra hoje.

## 4. Arquivos

- `src/hooks/buscaMenu.ts` — achata a árvore em itens (nome, caminho, rota, módulo) e aplica BM-03..BM-06.
- `src/components/layout/BuscaMenuDialog.tsx` — o diálogo (BM-02, BM-07..BM-10).
- `src/components/layout/TopBar.tsx` — liga a lupa, o item do "⋮" e o atalho Ctrl+K (BM-01).
- Testes: `src/hooks/buscaMenu.test.ts` (BM-03..BM-06, BM-08) e trava no `responsivoComponentes.test.ts` de que o
  diálogo usa o `DialogoResponsivo`.

## 5. Fora do escopo

- Buscar dentro dos dados (entidades, documentos etc.) ou nas telas abertas.
- Guardar as buscas recentes.
