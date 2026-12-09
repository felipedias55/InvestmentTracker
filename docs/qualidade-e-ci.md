# Qualidade e integração contínua — 28/10/2026

## Manutenção de dependências e CI — 09/12/2026

Esta rodada preserva o pipeline de testes e não cria deploy, base de demonstração ou funcionalidades financeiras.

- As duas infraestruturas referenciam explicitamente `System.Security.Cryptography.Pkcs` 9.0.21, corrigindo a versão transitiva 9.0.11 trazida pelo SqlClient. A referência deve ser reavaliada quando o mínimo exigido pelo pacote de origem já incorporar a correção. EF Core continua na família 10 adotada pelo projeto; não há alteração de modelo ou migration nesta manutenção.
- O lockfile web foi atualizado dentro das faixas existentes: Angular core/Material 22.3.2, CLI/build 22.3.0 e Vitest 4.1.12. A auditoria do lockfile passou de 29 avisos para nenhum no momento da consulta. Isso é evidência datada, não garantia de ausência de avisos futuros.
- `Directory.Build.props` habilita auditoria NuGet direta e transitiva. `dotnet restore -p:DependencyAudit=true --force-evaluate` bloqueia avisos altos/críticos e falhas na obtenção dos dados de auditoria. Avisos moderados continuam visíveis. Não há exclusão de advisories nem supressão das verificações.
- `npm run audit:ci` verifica também as dependências de desenvolvimento e bloqueia severidades alta/crítica. `npm ci --no-audit` apenas separa instalação e auditoria: a etapa seguinte executa a verificação explicitamente.
- `.github/dependabot.yml` configura atualizações semanais de npm, NuGet e GitHub Actions, com grupos de minor/patch e prefixos de commit em inglês. Regras `allow.update-types` limitam as atualizações rotineiras a minor/patch, sem restringir as atualizações de segurança. Mudanças principais ficam para uma atualização planejada. Angular, TypeScript e seus analisadores compartilham o grupo de compatibilidade. Não há merge automático; a configuração precisa chegar à branch padrão para o GitHub processá-la, e atualizações de segurança dependem das configurações do repositório.
- Checkout, setup-node, setup-dotnet e upload-artifact usam SHAs completos verificados nas tags oficiais, com a versão de referência no comentário. Essa entrega usa pinning por SHA, não um lockfile de Actions.
- `npm run test:ci` usa até dois workers Vitest, mantendo os timeouts e sem adicionar retries. Produz JUnit em `test-results/unit/results.xml`. A configuração local usual de `npm test` permanece disponível.
- Apresentação e E2E produzem JSON nas respectivas pastas de resultados; apresentação também preserva trace em falhas. Os relatórios TRX, JUnit e de navegador seguem como artefatos por sete dias.
- O resumo de cada job é produzido por `scripts/Write-QualitySummary.ps1`, inclusive quando uma etapa anterior falha. Ele diferencia `success`, `failure` e `skipped`, sem interpretar ausência de relatório como aprovação. Contagens e tempos continuam nos logs e relatórios das suítes.

Validação local de 09/12/2026:

| Verificação | Resultado |
| --- | --- |
| Instalação do lockfile corrigido | `npm ci --no-audit --no-fund` aprovado; o servidor Angular foi restaurado no host e porta anteriores após liberar o executável esbuild |
| Auditoria npm | Nenhuma vulnerabilidade informada, incluindo desenvolvimento |
| Auditoria NuGet | Nenhuma vulnerabilidade informada nas árvores dos projetos de testes .NET, incluindo dependências transitivas de ambos os módulos |
| Backend unitário | 333 aprovados |
| Integração SQL | 229 aprovados em bancos temporários |
| Angular / configuração CI | 202 aprovados; relatório JUnit gerado |
| Lint, formatação e build | Aprovados; pacote inicial de 470,08 kB, abaixo do aviso de 500 kB |
| Apresentação | 146 aprovados na rodada completa de 148 cenários; os dois casos móveis restantes foram corrigidos e passaram na repetição do cenário nos quatro perfis, cobrindo os 148 cenários distintos |
| E2E / API real | 34 aprovados; remoção da base temporária confirmada pelo wrapper |
| Resumo de jobs | Sintaxe PowerShell e preservação de `success`, `failure` e `skipped` verificadas localmente |
| Bloqueio NuGet | Um projeto de prova isolado com PKCS 9.0.11 foi recusado com `NU1903`; o projeto foi removido após preservar o relatório |

A validação visual corrigiu o teste de restauração de rolagem para respeitar a altura disponível após o desaparecimento de um aviso transitório, conforme a regra já existente em `rememberContext`. Os rótulos dos filtros Categoria/Setor de Ativos passam a permanecer flutuantes para não se sobreporem ao valor restaurado com as opções assíncronas. A repetição também confere a separação entre rótulo e valor. Não houve alteração de regras financeiras ou de performance da aplicação.

A consulta NuGet é feita nos projetos .NET e suas árvores, enquanto o `.esproj` do Angular é coberto pelo npm.

### Revisão das execuções hospedadas — 09/12/2026

Foram inspecionadas as execuções Quality #6 a #26 e os atualizadores do Dependabot desta rodada. Todas terminaram. Os erros de Quality se concentraram no mesmo cenário E2E do seletor de ativos; a #19 também registrou espera pelo segundo recebimento de proventos. As verificações de frontend, testes unitários e integração SQL passaram nessas execuções. O atualizador npm falhou ao tentar TypeScript 7, fora da faixa aceita pelo Angular atual, com erro de resolução agravado pela janela mínima de publicação dos pacotes.

- O seletor agora só consome Escape enquanto sua busca está aberta, inclusive no intervalo anterior à remoção do DOM. O E2E também espera o fechamento e a restauração do foco antes de fechar o formulário. Um teste unitário cobre duas teclas sem renderização intermediária.
- O teste de proventos aguarda e valida a resposta HTTP de cada registro antes de conferir o fechamento do formulário e a recarga. O trace da #19 mostrou uma segunda requisição pendente, sem resposta até o limite de 10 segundos do teste; não permite atribuir a demora definitivamente ao banco, à API ou ao proxy. Na aplicação, uma confirmação sem resposta deixa de bloquear indefinidamente: após 30 segundos, a interface libera a tentativa e preserva os valores e o mesmo request ID para a verificação idempotente. Um teste cobre cancelamento por timeout e nova tentativa sem trocar a solicitação. Não foi alterado o cálculo financeiro.
- Uma ocorrência semelhante apareceu no E2E local de realização de fatura durante esta revisão. O salvamento dos cadastros e do planejamento de Finanças pessoais também passa a aguardar e validar a resposta de gravação antes de conferir o fechamento do diálogo. Os testes mantêm as verificações de valores, saldos e independência dos investimentos.
- O Dependabot usa `allow.update-types`, pois `groups.update-types` apenas define agrupamentos e permitia PRs individuais de versões principais. A janela de publicação e as auditorias continuam habilitadas.
- Push dispara o CI apenas na `main`; PRs e acionamento manual continuam cobertos. Isso evita a execução duplicada de push e PR para cada branch do Dependabot.
- O ambiente jsdom simula também `scrollIntoView`, ausente nessa implementação de DOM, para que o teste de reorganização do Dashboard não registre um TypeError de API de navegador. Playwright continua verificando a rolagem real. A configuração Vitest usa extensão `.mts`, declarando explicitamente seu formato ESM sem alterar o tipo de módulo de toda a aplicação nem suprimir o aviso do Vite.

Esses ajustes precisam ser enviados para produzir uma nova execução hospedada; os resultados anteriores não validam o código corrigido.

Validação local final dos ajustes: 204 testes Angular aprovados com a configuração `.mts`, sem o TypeError de rolagem e sem o aviso anterior de módulo do Vite; os 34 E2E passaram em uma execução completa, em desktop e celular, e o wrapper confirmou a remoção da base temporária. Lint, formatação das configurações, análise das regras YAML e build de produção também passaram; o pacote inicial ficou em 470,75 kB. Os testes de navegador mantêm zero retries e não houve aumento global dos limites de tempo. O trace da primeira ocorrência local de espera ficou preservado em `local-reports/ci-diagnostics`, ignorado pelo Git.

Referências: [auditoria NuGet](https://learn.microsoft.com/en-us/nuget/concepts/auditing-packages), [aviso Microsoft do PKCS](https://github.com/dotnet/announcements/issues/468), [configuração do Dependabot](https://docs.github.com/en/code-security/reference/supply-chain-security/dependabot-options-reference) e [segurança de dependências das Actions](https://docs.github.com/en/actions/concepts/security/workflow-dependency-lockfiles).

## Ferramentas e versões

O projeto passa a declarar o SDK .NET em `global.json`: 10.0.401, aceitando patches posteriores da mesma faixa 10.0.4xx e recusando versões de prévia. A versão Node de referência está em `.nvmrc` (24.19.0); o package.json conserva npm 12.0.2. O CI usa essas referências.

ESLint 10 já estava presente, mas sem configuração. A configuração plana `eslint.config.mjs` combina ESLint, typescript-eslint e angular-eslint, incluindo TypeScript de produção, testes, E2E, configurações TS e templates Angular externos ou inline. Dependências de análise ficam em devDependencies, com versões resolvidas no lockfile. `jest-editor-support`, sem uso nos imports do projeto, foi removido junto de suas dependências exclusivas.

## Verificações locais

No diretório `frontend/InvestmentTracker.Web`:

```powershell
npm ci
npm run lint
npm run format:check
npm test -- --watch=false
npm run build
npm run test:presentation
npm run test:e2e
```

`test:e2e` exige Windows/LocalDB, conforme [testes de ponta a ponta](testes-e2e.md). Na raiz, as etapas .NET equivalentes ao CI são:

```powershell
dotnet test tests/InvestmentTracker.UnitTests --configuration Release
dotnet test tests/InvestmentTracker.IntegrationTests --configuration Release
```

A integração usa `ConnectionStrings:TestDatabase` e substitui o nome por uma base própria. O E2E cria outra base exclusiva pelo wrapper. Nenhum comando deve apontar os testes para a carteira pessoal.

## Escopo da análise e da formatação

- `npm run lint` reprova erros e avisos. Usa regras recomendadas, incluindo variáveis/imports não utilizados, expressões sem efeito e literais numéricos que perdem precisão. O build Angular continua responsável pela verificação de tipos e compilação dos templates; esta primeira configuração ESLint não exige análise com informações de tipos.
- `any` permanece permitido apenas nos testes e fixtures E2E. A exigência de migrar injeção por construtor para `inject` foi desativada: ambos continuam suportados e a migração não pertence a esta entrega.
- Comparações `value == null` nos templates continuam permitidas de propósito, cobrindo tanto null quanto undefined nos DTOs. Outras comparações continuam sujeitas à regra de igualdade estrita.
- `npm run format:check` verifica arquivos JSON/MJS/CJS de configuração do frontend, `.prettierrc`, `global.json` e os workflows YAML. `npm run format` formata esse mesmo conjunto. Não foi aplicada reformatação em massa de TS/HTML/CSS existentes, nem esse comando declara que esses fontes seguem integralmente o estilo Prettier. Fins de linha locais são preservados para permitir uso em Windows e Linux.
- Templates usam o conjunto recomendado Angular. Isso não representa auditoria formal de acessibilidade nem habilita automaticamente todas as regras de acessibilidade.

## Correções encontradas pela primeira execução

Foram removidos um import e um argumento de callback não utilizados, e o marcador temporário do simulador passou a usar um if explícito no lugar de uma expressão condicional sem resultado consumido.

O editor de estratégias comparava valores fixos com o literal `999999999999999.99`, que não é representável exatamente como Number em JavaScript. A verificação agora preserva a string decimal e valida até 15 dígitos inteiros e duas casas, correspondendo ao limite do backend. O teste aceita o máximo exato, rejeita 10^15 e uma terceira casa decimal e conserva a string enviada para a API. Percentuais mantêm o limite de 100%.

Os testes jsdom recebem mocks explícitos de scrollTo e confirm (recusa por padrão). Casos de descarte continuam configurando suas próprias respostas. Não há supressão genérica de console ou de erros; os testes de navegador continuam exercitando APIs reais.

## Workflow preparado

`.github/workflows/quality.yml` é executado em push na `main`, pull request e acionamento manual, com dois jobs:

| Job | Ambiente | Verificações |
| --- | --- | --- |
| Frontend | Ubuntu 24.04 | npm ci, lint, formatação de configurações, testes Angular, build de produção e apresentação Playwright |
| Backend e dados | Windows 2025 / LocalDB | SDK fixado, testes unitários .NET, integração SQL em base temporária e E2E com API real em outra base temporária |

O workflow usa somente permissão de leitura do repositório, cache de download npm, limites de duração e artefatos de testes com retenção de sete dias. Não recebe conexão de produção, chaves de cotações ou dados pessoais. Não há publicação/deploy.

As suítes Playwright agora isolam suas saídas em `test-results/presentation/` e `test-results/e2e/`. A primeira execução simultânea revelou colisão dos diretórios temporários de trace; separar outputDir evita que a limpeza de uma suíte remova os arquivos da outra. As portas 65455 e 65454 também permanecem separadas.

O workflow foi preparado e sua sintaxe YAML conferida localmente. Após o envio das alterações, o usuário confirmou nesta conversa que a primeira execução do CI no GitHub deu certo. A consolidação e a validação inicial do CI ficam encerradas com base nessa confirmação; não foi feita inspeção independente dos logs remotos nesta atualização.

## Referências de configuração

- [Compatibilidade do typescript-eslint](https://typescript-eslint.io/users/dependency-versions/).
- [Configuração plana e templates inline no angular-eslint](https://github.com/angular-eslint/angular-eslint/blob/main/docs/CONFIGURING_ESLINT.md).
- [setup-dotnet e global.json](https://github.com/actions/setup-dotnet).
- [Ferramentas da imagem Windows 2025](https://github.com/actions/runner-images/blob/main/images/windows/Windows2025-Readme.md).

## Validação desta entrega

Validação local final em **28/10/2026**:

| Verificação | Resultado |
| --- | --- |
| Instalação limpa do lockfile | `npm ci --ignore-scripts --no-audit --no-fund` aprovado; não é auditoria de vulnerabilidades |
| ESLint | Sem erros ou avisos |
| Prettier / sintaxe YAML | Configurações e workflow aprovados |
| .NET Release | 214 unitários e 149 de integração aprovados |
| Angular | 130 testes aprovados em 26 arquivos, sem os avisos jsdom de confirm/scrollTo |
| Apresentação | 60 cenários aprovados em 2,6 minutos |
| E2E com API real | 12 cenários aprovados em 1,2 minuto; remoção da base temporária confirmada |
| Build Angular | Aprovado, pacote inicial de 455,77 kB, abaixo do orçamento preservado de 500 kB |

Total local: **565 testes/cenários aprovados**. A repetição das duas suítes de navegador ocorreu simultaneamente, com diretórios independentes, confirmando a correção da colisão dos traces. Os testes com banco usaram somente bases temporárias. O sucesso da primeira execução hospedada foi posteriormente confirmado pelo usuário.
