# Guia de Deploy no Painel ICP (iContainer)

Este guia documenta o passo a passo para a publicação da API (Back-end .NET 10) e do Frontend (React + Vite) no Painel ICP via integração com o GitHub, incluindo as variáveis de ambiente necessárias e seus respectivos valores padrões.

---

## 📌 Sumário
1. [Configurações Prévias no GitHub](#1-configurações-prévias-no-github)
2. [Deploy da API (Back-end)](#2-deploy-da-api-back-end)
   * [Variáveis de Ambiente Necessárias (API)](#variáveis-de-ambiente-necessárias-api)
3. [Deploy do Frontend (React + Vite)](#3-deploy-do-frontend-react--vite)
   * [Variáveis de Ambiente Obrigatórias do Frontend](#variáveis-de-ambiente-obrigatórias-do-frontend)
4. [Como Testar e Validar a API (Swagger)](#4-como-testar-e-validar-a-api-swagger)

---

## 🔑 1. Configurações Prévias no GitHub
Antes de iniciar no painel ICP, crie um **Fine-grained Personal Access Token** no GitHub (Settings -> Developer Settings -> Personal access tokens -> Fine-grained tokens) com as seguintes permissões para o repositório `josemaramorim/Versatus.Core`:
* **Repository permissions -> Webhooks:** `Read and Write`
* **Repository permissions -> Contents:** `Read and Write`

Cadastre este Token no Painel ICP em **Configurações -> Aba Integrações -> Adicionar credencial**.

---

## 🖥️ 2. Deploy da API (Back-end)

Crie uma aplicação Standalone no painel ICP (**Aplicações -> Standalone**):

* **Nome da Aplicação:** `versatus-api`
* **Tecnologia (Aplicação):** `DotNet`
* **Versão do .NET:** `10.0`
* **Domínio Principal:** O subdomínio da API (ex: `api.seudominio.com`)
* **Origem dos Arquivos:** `GitHub`
* **Credencial GitHub:** Selecione a credencial criada no painel.
* **Repositório:** `josemaramorim/Versatus.Core`
* **Branch:** `develop`
* **Pasta do Projeto:** `src/Versatus.WebAPI` *(Certifique-se de incluir o **I** no final, pois o nome é WebAPI e não WebAP)*
* **Comando de Build:** `dotnet publish src/Versatus.WebAPI/Versatus.WebAPI.csproj -c Release -o /app` *(se o painel solicitar)*
* **Script de Execução:** `dotnet /app/Versatus.WebAPI.dll` *(ou `dotnet Versatus.WebAPI.dll`, caso a saída não seja mapeada para /app)*
* **Porta da Aplicação / Porta Externa:** `8080` (Porta padrão do .NET Core em contêineres) ou `5105` (se desejar manter a porta de desenvolvimento local).

### 🌐 Variáveis de Ambiente Necessárias (API)

Defina as seguintes chaves de configuração na seção de variáveis de ambiente do painel ICP:

| Nome da Variável | Valor Padrão (Local Fallback) | Descrição |
| :--- | :--- | :--- |
| `CONNECTIONSTRINGS__WRITECONNECTION` | `Server=localhost\SQLEXPRESS2008;Database=versatus;User Id=sa;Password=<SENHA>;TrustServerCertificate=True;` | Connection string de Escrita para o banco principal (Master). |
| `CONNECTIONSTRINGS__READCONNECTION` | `Server=localhost\SQLEXPRESS2008;Database=versatus;User Id=sa;Password=<SENHA>;TrustServerCertificate=True;` | Connection string de Leitura para a réplica de banco (Read Replica). |
| `SECURITY__STRANGLERAPIKEY` | `SUA_CHAVE_SUPER_SECRETA_DE_INTEGRACAO_2026` | API Key de segurança para autenticação das integrações de microsserviços. |
| `CORS__ALLOWEDORIGINS` | `http://localhost:5173,http://localhost:3000` | Origens permitidas pela política de CORS. **Em produção, adicione o domínio do Frontend** (ex: `https://versatus-dev.versatusapp.com.br`). Múltiplos domínios separados por vírgula. |
| `ASPNETCORE_ENVIRONMENT` | `Production` | Define o ambiente de execução da aplicação ASP.NET Core (ex: `Production` ou `Development`). |
| `ASPNETCORE_URLS` | `http://+:8080` | Define a porta e host em que o Kestrel escutará (caso queira trocar para a porta `5105`, defina como `http://+:5105`). |

> 💡 **Dica de Preenchimento para `CONNECTIONSTRINGS__WRITECONNECTION` e `CONNECTIONSTRINGS__READCONNECTION` no ICP:**
> * **Opção Recomendada (Conexão Interna Docker):**
>   `Server=sql-server-2022;Database=versatus;User Id=sa;Password=<SENHA>;TrustServerCertificate=True;`
> * **Opção Alternativa (IP Externo da VPS):**
>   `Server=IP_DO_SEU_SERVIDOR_VPS;Database=versatus;User Id=sa;Password=<SENHA>;TrustServerCertificate=True;`
> * ⚠️ *A senha do SQL Server do ICP é diferente da senha local e não deve ser escrita neste arquivo (repositório público): configure-a direto nas variáveis de ambiente do ICP.*
> * 💡 *Se ainda não possuir réplica de leitura separada, preencha ambas as variáveis com o mesmo valor de connection string.*

---

## 🎨 3. Deploy do Frontend (React + Vite)

Crie uma aplicação Standalone no painel ICP (**Aplicações -> Standalone**):

* **Nome da Aplicação:** `versatus-frontend`
* **Tecnologia (Aplicação):** `NodeJS` (Versão `20` ou superior)
* **Domínio Principal:** O domínio de acesso dos usuários (ex: `app.seudominio.com`)
* **Origem dos Arquivos:** `GitHub`
* **Credencial GitHub:** Selecione a credencial criada no painel.
* **Repositório:** `josemaramorim/Versatus.Core`
* **Branch:** `develop`
* **Pasta do Projeto:** `src/Versatus.Frontend`
* **Comando de Build:**
  ```bash
  npm install && npm run build
  ```
* **Script de Execução:**
  ```bash
  npx serve -s dist -l 3000
  ```
* **Porta da Aplicação / Porta Externa:** `3000`

### 🌐 Variáveis de Ambiente Obrigatórias do Frontend

O frontend utiliza variáveis do Vite (`VITE_*`) que são **embutidas no JavaScript durante o build**. É obrigatório configurá-las **antes** de disparar o deploy.

| Nome da Variável | Valor em Produção | Descrição |
| :--- | :--- | :--- |
| `VITE_API_BASE_URL` | `https://erp-api-dev.versatusapp.com.br` | URL base completa da API. Todas as chamadas de dados serão prefixadas com este valor. Em desenvolvimento local, deixe vazio. |
| `VITE_API_KEY` | `SUA_CHAVE_SUPER_SECRETA_DE_INTEGRACAO_2026` | API Key enviada automaticamente no cabeçalho `X-Api-Key` em todas as requisições ao back-end. Deve ter o mesmo valor que `SECURITY__STRANGLERAPIKEY` na API. |

> ⚠️ **Atenção:** Como as variáveis `VITE_*` são injetadas **no momento do build**, qualquer alteração nelas exige um **novo deploy completo** para ter efeito. Não basta reiniciar o contêiner.

---

## 🔍 4. Como Testar e Validar a API (Swagger)
Para verificar se a API foi publicada com sucesso e está respondendo:

1. **Acesso ao Swagger:**
   * Abra seu navegador no endereço: `https://api.seudominio.com/swagger` *(certifique-se de digitar com a letra **r** no final)*.
   * A página da documentação interativa deverá carregar exibindo os endpoints.
2. **Comportamento Esperado de Bloqueio (Erro 401):**
   * Se tentar acessar um endpoint de dados diretamente (ex: `https://api.seudominio.com/api/entidade/paginado`), a API retornará a mensagem em formato de texto limpo UTF-8:
     > `Acesso não autorizado via API Key.`
   * Isto confirma que o contêiner está rodando e a segurança da API está ativa.
