import { expect, test } from '@playwright/test';
import { testDashboard, testPortfolio } from '../src/app/features/allocation/allocation.test-data';

test('manutenção edita a regra anual a partir da competência escolhida', async ({ page }, info) => {
  const id = 'aa89e84d-bb7d-4ca5-966f-cfd2fd48c756';
  let saved = false;
  await page.route('**/api/personal-finance/**', route => {
    const url = new URL(route.request().url());
    if (url.pathname.endsWith('/catalogs')) return route.fulfill({ json: {
      accounts: [], cards: [{ id: 4, name: 'Cartão', archived: false }],
      categories: [{ id: 1, name: 'Serviços', archived: false }, { id: 2, name: 'Software', archived: false }],
    } });
    if (url.pathname.endsWith('/maintenance')) return route.fulfill({ json: {
      today: '2026-12-07', items: [{ id, name: 'Assinatura', currency: 'BRL', accountId: null, cardId: 4, credit: true,
        firstCompetence: '2026-10-05', suggestedFrom: '2027-01-05', intervalMonths: saved ? 12 : 1,
        categoryId: saved ? 2 : 1, amount: saved ? '180.00' : '25.00', status: 'Active' }],
    } });
    if (url.pathname.endsWith('/' + id)) {
      const from = url.searchParams.get('from');
      expect(['2027-01-05', '2026-11-01']).toContain(from);
      return route.fulfill({ json: {
        position: from === '2026-11-01' ? 1 : 3, competence: from === '2026-11-01' ? '2026-11-05' : '2027-01-05',
        due: from === '2026-11-01' ? '2026-11-05' : '2027-01-05', intervalMonths: 1, endCompetence: null,
        categoryId: 1, amount: '25.00', estimated: false,
        preserved: [{ position: 1, competence: '2026-11-05', fields: 'Realização registrada' }],
      } });
    }
    expect(url.pathname).toBe('/api/personal-finance/expenses/maintenance/' + id + '/1');
    expect(route.request().method()).toBe('PUT');
    expect(route.request().postDataJSON()).toEqual({ expectedCompetence: '2026-11-05', competence: '2026-11-10',
      due: '2026-11-15', intervalMonths: 12, endCompetence: '2027-11-30', categoryId: 2, amount: '180.00', estimated: true });
    saved = true;
    return route.fulfill({ status: 204 });
  });

  await page.goto('/personal-finance/expense-maintenance');
  await expect(page.getByRole('heading', { name: 'Manutenção de despesas' })).toBeVisible();
  await page.getByRole('button', { name: 'Editar regra' }).click();
  await expect(page.getByLabel('Nova competência inicial')).toHaveValue('2027-01-05');
  await page.getByLabel('Aplicar a partir da competência').fill('2026-11-01');
  await expect(page.getByRole('button', { name: 'Salvar regra' })).toBeDisabled();
  await page.getByRole('button', { name: 'Carregar regra' }).click();
  await expect(page.getByLabel('Nova competência inicial')).toHaveValue('2026-11-05');
  await page.getByText('Ocorrências com registros preservados (1)').click();
  await expect(page.getByText('05/11/2026 · Realização registrada')).toBeVisible();
  await page.getByLabel('Nova competência inicial').fill('2026-11-10');
  await page.getByLabel('Nova data inicial de cobrança').fill('2026-11-15');
  await page.getByLabel('Intervalo em meses (12 para anual)').fill('12');
  await page.getByLabel('Última competência (opcional)').fill('2027-11-30');
  await page.getByLabel('Valor por ocorrência').fill('180,00');
  await page.getByRole('combobox', { name: 'Categoria', exact: true }).selectOption({ label: 'Software' });
  await page.getByRole('checkbox', { name: 'Valor estimado' }).check();
  await page.getByRole('button', { name: 'Salvar regra' }).click();
  await expect(page.getByRole('status').getByText('Regra da recorrência atualizada.')).toBeVisible();
  await expect(page.getByText('Anual · BRL 180,00 · Ativa')).toBeVisible();
  if (info.project.name.startsWith('celular')) await page.setViewportSize({ width: 320, height: 700 });
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
});

test('recorrência separa as ocorrências por mês, abre a data correta e altera a regra da série', async ({ page }) => {
  await page.clock.setFixedTime(new Date('2026-12-04T12:00:00-03:00'));
  const id = '54baa57f-78f5-4b48-9ee3-22d7c5af7564';
  const expense = {
    id, kind: 'Recurring', name: 'Assinatura', categoryId: 2, currency: 'BRL', amount: '90.00',
    accountId: 1, cardId: null, credit: false, count: null, status: 'Pending',
    paid: '0.00', returned: '0.00', pending: '90.00', estimated: false, forReview: false,
    merchant: null, notes: null, realized: false, settlements: [],
  };
  const older = { ...expense, position: 0, competence: '2026-11-01', due: '2026-11-25', overdue: true };
  let current = { ...expense, position: 1, competence: '2026-12-01', due: '2026-12-03', overdue: true };
  const otherMonth = { ...expense, position: 2, competence: '2027-01-01', due: '2026-12-20', overdue: false };
  await page.route('**/api/personal-finance/**', route => {
    const path = new URL(route.request().url()).pathname;
    if (path.endsWith('/catalogs')) return route.fulfill({ json: {
      accounts: [{ id: 1, name: 'Conta', currency: 'BRL', restricted: false, archived: false }],
      cards: [], categories: [{ id: 2, name: 'Software', archived: false }],
    } });
    if (path.endsWith('/expenses')) return route.fulfill({ json: { today: '2026-12-04', month: '2026-12', items: [older, current, otherMonth] } });
    expect(path).toBe('/api/personal-finance/expenses/' + id + '/occurrences/1/series');
    if (route.request().method() === 'GET') return route.fulfill({ json: [] });
    expect(route.request().postDataJSON()).toEqual({ action: 'Reschedule', amount: null, resumeOn: null, due: '2026-12-18' });
    current = { ...current, due: '2026-12-18', overdue: false };
    return route.fulfill({ status: 204 });
  });

  await page.goto('/personal-finance/expenses');
  const headings = page.getByRole('heading', { name: 'Assinatura', exact: true });
  await expect(headings).toHaveCount(1);
  await expect(page.getByText(/Recorrente · Ocorrência 2/)).toBeVisible();
  const view = page.getByRole('combobox', { name: 'Organizar por' });
  await view.selectOption('due');
  await expect(headings).toHaveCount(2);
  await view.selectOption('competence');
  await expect(headings).toHaveCount(1);

  const overdue = page.getByText('Pendências vencidas fora do recorte (1)');
  await overdue.click();
  const oldRow = page.locator('article').filter({ hasText: 'Ocorrência 1' });
  await oldRow.getByRole('button', { name: 'Registrar pagamento' }).click();
  await expect(page.getByLabel('Data efetiva')).toHaveValue('2026-11-25');
  await page.getByRole('button', { name: 'Voltar', exact: true }).click();
  await oldRow.getByRole('button', { name: 'Corrigir só esta ocorrência' }).click();
  await expect(page.getByLabel('Vencimento', { exact: true })).toHaveValue('2026-11-25');
  await page.getByRole('button', { name: 'Voltar', exact: true }).click();
  await overdue.click();

  await page.getByRole('button', { name: 'Alterar recorrência' }).click();
  await expect(page.getByRole('combobox', { name: 'Alteração' })).toHaveValue('Reschedule');
  await expect(page.getByLabel('Novo vencimento')).toHaveValue('2026-12-03');
  await page.getByLabel('Novo vencimento').fill('2026-12-18');
  await page.getByRole('button', { name: 'Salvar', exact: true }).click();
  await expect(page.getByText(/Vencimento 18\/12\/2026/)).toBeVisible();
});

test('projeção simula na conta de origem e usa o vencimento da fatura selecionada', async ({ page }, info) => {
  await page.clock.setFixedTime(new Date('2027-05-03T12:00:00-03:00'));
  const requests: URLSearchParams[] = [];
  const today = '2027-05-03';
  const options = {
    accounts: [{ id: 1, name: 'Conta da casa', currency: 'BRL', archived: false }],
    cards: [{ id: 3, name: 'Cartão USD', currency: 'USD', archived: false }],
  };
  await page.route('**/api/personal-finance/**', route => {
    const url = new URL(route.request().url());
    expect(url.pathname).toBe('/api/personal-finance/projection');
    expect(route.request().method()).toBe('GET');
    const params = url.searchParams;
    requests.push(params);
    const amount = params.get('amount');
    const byCard = params.has('cardId');
    const closing = amount ? '-150.00' : '50.00';
    const invoice = {
      id: 'invoice', name: 'Fatura internacional', due: '2027-05-10', accountId: 1, currency: 'USD',
      amount: '60.00', accountAmount: null, estimated: false, issue: 'MissingEquivalent',
      link: { page: 'statements', month: '2027-04', cardId: 3 },
    };
    const simulation = { id: 'simulation', name: 'Saída simulada', due: today, accountId: 1, currency: 'BRL',
      amount: amount ?? '0.00', accountAmount: amount, estimated: false, issue: null, link: null };
    return route.fulfill({ json: {
      today, end: byCard ? '2027-05-10' : params.get('end') ?? '2027-06-02', focusAccountId: 1, options,
      statement: byCard ? { cardId: 3, cardName: 'Cartão USD', cycle: '2027-04', due: '2027-05-10', accountId: 1, suggested: !params.has('cycle') } : null,
      incomplete: byCard, issues: byCard ? [invoice] : [],
      accounts: [{ id: 1, name: 'Conta da casa', currency: 'BRL', opening: '1000.00', closing, minimum: closing,
        incomplete: byCard, shortfall: amount ? { date: '2027-05-10', amount: '150.00', items: [] } : null,
        days: [{ date: today, balance: amount ? '800.00' : '1000.00', items: amount ? [simulation] : [] }],
      }],
      totals: [{ currency: 'BRL', opening: '1000.00', closing, minimum: closing }],
      next: null,
      simulation: amount ? { accountId: 1, date: today, currency: 'BRL', amount, status: 'Shortfall' } : null,
    } });
  });

  if (info.project.name.startsWith('celular')) await page.setViewportSize({ width: 320, height: 700 });
  await page.goto('/personal-finance/projection?accountId=1');
  await expect(page.getByRole('heading', { name: 'Projeção de caixa', exact: true })).toBeVisible();
  await expect(page.getByRole('heading', { name: 'De 03/05/2027 a 02/06/2027' })).toBeVisible();
  await expect(page.getByRole('combobox', { name: 'Conta em foco' })).toHaveValue('1');
  await page.getByLabel('Valor da saída').fill('200,00');
  await expect(page.getByRole('heading', { name: 'Consolidado por moeda' })).toBeHidden();
  await page.getByRole('button', { name: 'Calcular projeção' }).click();
  await expect(page.getByText('Primeiro dia com saldo negativo')).toBeVisible();
  await expect(page.getByText(/Falta BRL 150,00/)).toBeVisible();
  expect(Object.fromEntries(requests.at(-1) ?? [])).toMatchObject({ accountId: '1', end: '2027-06-02', amount: '200.00', date: today });

  await page.getByRole('combobox', { name: 'Horizonte de cálculo' }).selectOption('statement');
  await expect(page.getByRole('combobox', { name: 'Cartão', exact: true })).toHaveValue('3');
  await page.getByRole('button', { name: 'Calcular projeção' }).click();
  await expect(page.getByRole('heading', { name: 'De 03/05/2027 a 10/05/2027' })).toBeVisible();
  await expect(page.getByRole('heading', { name: 'Projeção incompleta' })).toBeVisible();
  await expect(page.getByText('Valor na moeda da conta a definir')).toBeVisible();
  expect(Object.fromEntries(requests.at(-1) ?? [])).toEqual({ cardId: '3' });
  await expect(page.getByRole('link', { name: 'Fatura internacional' })).toHaveAttribute('href', '/personal-finance/statements?cycle=2027-04&cardId=3');
  await page.getByRole('button', { name: 'Ocultar valores', exact: true }).click();
  await expect(page.getByText('USD 60,00')).toHaveCount(0);
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
});

test('calendário alterna as visões, detalha o dia e abre a ocorrência filtrada', async ({ page }, info) => {
  await page.clock.setFixedTime(new Date('2026-12-07T12:00:00-03:00'));
  const id = 'e43ca7fb-8d98-4549-8a86-72ee18172a8f';
  const date = '2026-12-07';
  const options = {
    accounts: [{ id: 1, name: 'Conta da casa', currency: 'BRL', archived: false }],
    cards: [{ id: 3, name: 'Cartão internacional', currency: 'USD', archived: false }],
    categories: [{ id: 2, name: 'Serviços', currency: null, archived: false }],
  };
  const expense = {
    id, position: 0, kind: 'Single', name: 'Internet', categoryId: 2, currency: 'BRL', amount: '90.00',
    competence: date, due: date, accountId: 1, cardId: null, credit: false, count: null,
    status: 'Pending', paid: '0.00', returned: '0.00', pending: '90.00', overdue: false, estimated: false,
    forReview: true, merchant: 'Operadora', notes: 'Conferir assinatura', realized: false, settlements: [],
  };
  const requests: URLSearchParams[] = [];
  await page.route('**/api/personal-finance/**', route => {
    const url = new URL(route.request().url());
    if (url.pathname.endsWith('/catalogs')) return route.fulfill({ json: options });
    if (url.pathname.endsWith('/expenses')) {
      expect(url.searchParams.get('month')).toBe('2026-12');
      return route.fulfill({ json: { month: '2026-12', today: date, items: [expense, { ...expense, id: 'other', name: 'Outra despesa' }] } });
    }
    expect(url.pathname).toBe('/api/personal-finance/calendar');
    const params = url.searchParams;
    requests.push(params);
    const view = params.get('view');
    const cash = view === 'Cash';
    const amount = { kind: cash ? 'StatementPayment' : view === 'Agenda' ? 'DirectPending' : 'Expense',
      currency: cash ? 'USD' : 'BRL', amount: cash ? '20.00' : '90.00', accountId: 1 };
    const period = (periodDate: string, included: boolean) => ({ date: periodDate, count: included ? 1 : 0, totals: included ? [amount] : [] });
    const months = Array.from({ length: 12 }, (_, i) => period('2026-' + String(i + 1).padStart(2, '0') + '-01', i === 11));
    const days = params.has('month') ? Array.from({ length: 31 }, (_, i) => period('2026-12-' + String(i + 1).padStart(2, '0'), i === 6)) : [];
    return route.fulfill({ json: {
      today: date, options, annual: period('2026-01-01', true), selected: period(params.has('day') ? date : '2026-12-01', true),
      months, days, categories: cash ? [] : [{ id: 2, name: 'Serviços', count: 1, totals: [amount] }],
      earlierOverdue: [], earlierOverdueCount: 0, page: 1, pageSize: 50, total: 1,
      entries: [{
        id: 'entry', date, name: cash ? 'Fatura internacional' : expense.name, kind: amount.kind,
        categoryId: cash ? null : 2, forReview: !cash, overdue: false, amounts: [amount], notes: expense.notes, merchant: expense.merchant,
        link: cash ? { page: 'statements', month: '2026-11', cardId: 3 } : { page: 'expenses', month: '2026-12', expenseId: id, position: 0 },
      }],
    } });
  });

  if (info.project.name.startsWith('celular')) await page.setViewportSize({ width: 320, height: 700 });
  await page.goto('/personal-finance/calendar');
  const totals = page.getByRole('region', { name: 'Totais do calendário' });
  await expect(totals.getByText('Despesas a pagar').first()).toBeVisible();
  await page.getByRole('button', { name: /7 de dezembro de 2026, 1 lançamento/ }).click();
  await expect(totals.getByRole('heading', { name: 'Totais de 07/12/2026' })).toBeVisible();
  expect(requests.at(-1)?.get('day')).toBe('7');
  await expect(totals.getByRole('heading', { name: 'Totais do mês · 12/2026' })).toBeVisible();
  await expect(totals.getByRole('heading', { name: 'Totais do ano · 2026' })).toBeVisible();

  await page.getByRole('button', { name: 'Caixa realizado', exact: true }).click();
  await expect(totals.getByText('USD 20,00').first()).toBeVisible();
  await expect(page.getByRole('link', { name: 'Fatura internacional' })).toHaveAttribute('href', '/personal-finance/statements?cycle=2026-11&cardId=3');
  await page.getByRole('button', { name: 'Ocultar valores', exact: true }).click();
  await expect(page.getByText('USD 20,00')).toHaveCount(0);
  await expect(totals.getByText('••••••').first()).toBeVisible();
  await page.getByRole('button', { name: 'Ano', exact: true }).click();
  await expect(totals.getByRole('heading', { name: 'Totais de 07/12/2026' })).toHaveCount(0);
  await page.getByRole('button', { name: 'dezembro 1 lançamento' }).click();
  await expect(page.getByRole('button', { name: 'Mês', exact: true })).toHaveAttribute('aria-pressed', 'true');

  await page.getByRole('button', { name: 'Competência', exact: true }).click();
  await page.getByRole('button', { name: 'Serviços', exact: true }).click();
  await expect.poll(() => requests.at(-1)?.get('categoryId')).toBe('2');
  await expect(page.getByRole('combobox', { name: 'Categoria', exact: true })).toHaveValue('2');
  await page.getByRole('combobox', { name: 'Conta', exact: true }).selectOption('1');
  await page.getByRole('combobox', { name: 'Cartão', exact: true }).selectOption('3');
  await page.getByRole('checkbox', { name: 'Para revisar' }).check();
  await page.getByRole('searchbox', { name: 'Buscar lançamentos' }).fill('assinatura');
  await expect.poll(() => Object.fromEntries(requests.at(-1)?.entries() ?? []))
    .toMatchObject({ view: 'Competence', categoryId: '2', accountId: '1', cardId: '3', forReview: 'true', search: 'assinatura' });
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
  await page.getByRole('link', { name: 'Internet', exact: true }).click();
  await expect(page.getByRole('heading', { name: 'Internet', exact: true })).toBeVisible();
  await expect(page.getByRole('heading', { name: 'Outra despesa' })).toHaveCount(0);
  await page.getByRole('button', { name: 'Ver todas as despesas do mês' }).click();
  await expect(page.getByRole('heading', { name: 'Outra despesa' })).toBeVisible();
});

test('visão geral mantém os vencimentos de fim de mês acessíveis desde o dia 1', async ({ page }) => {
  await page.clock.setFixedTime(new Date('2026-12-01T15:00:00Z'));
  const totals = [
    { kind: 'DirectPending', currency: 'BRL', amount: '590.00' },
    { kind: 'StatementPending', currency: 'BRL', amount: '80.00' },
  ];
  const expense = { overdue: false, amounts: [{ currency: 'BRL', amount: '10.00' }], link: { page: 'expenses', month: '2026-12' } };
  const early = Array.from({ length: 49 }, (_, index) => ({
    ...expense, id: 'early-' + index, name: 'Despesa ' + (index + 1), date: '2026-12-05',
  }));
  await page.route('**/api/personal-finance/**', route => {
    const url = new URL(route.request().url());
    if (url.pathname.endsWith('/status')) return route.fulfill({ json: { status: 'ok' } });
    if (url.pathname.endsWith('/cash')) return route.fulfill({ json: { asOf: '2026-12-01', totals: [] } });
    if (url.pathname.endsWith('/projection')) return route.fulfill({ json: { totals: [] } });
    expect(url.pathname).toBe('/api/personal-finance/calendar');
    const agendaPage = Number(url.searchParams.get('page'));
    expect(Object.fromEntries(url.searchParams)).toEqual({ view: 'Agenda', year: '2026', month: '12', page: String(agendaPage) });
    return route.fulfill({ json: {
      page: agendaPage, pageSize: 50, total: 51, earlierOverdueCount: 0, selected: { totals },
      entries: agendaPage === 1 ? [...early,
        { id: 'invoice', name: 'Fatura prevista', date: '2026-12-23', overdue: false, detail: 'Inclui cobranças previstas',
          amounts: [{ currency: 'BRL', amount: '80.00' }], link: { page: 'statements', month: '2026-12', cardId: 3 } },
      ] : [{ ...expense, id: 'late', name: 'Conta de telefone', date: '2026-12-26', amounts: [{ currency: 'BRL', amount: '100.00' }] }],
    } });
  });

  await page.goto('/personal-finance');
  const agenda = page.getByRole('region', { name: 'Vencimentos do mês' });
  const summary = page.getByRole('region', { name: 'BRL', exact: true });
  await expect(agenda.getByRole('link', { name: 'Fatura prevista' })).toBeVisible();
  await expect(agenda.getByText('23/12/2026 · Inclui cobranças previstas')).toBeVisible();
  await expect(summary.getByText('BRL 80,00')).toBeVisible();
  await agenda.getByRole('button', { name: 'Próxima página' }).click();
  await expect(agenda.getByRole('link', { name: 'Conta de telefone' })).toBeVisible();
  await expect(summary.getByText('BRL 590,00')).toBeVisible();
  await expect(summary.getByText('BRL 80,00')).toBeVisible();
  await agenda.getByRole('button', { name: 'Página anterior' }).click();
  await expect(agenda.getByRole('link', { name: 'Fatura prevista' })).toBeVisible();
});

test('visão geral separa o saldo para o cartão mesmo quando não há fatura vencendo no mês', async ({ page }) => {
  await page.clock.setFixedTime(new Date('2026-12-08T15:00:00Z'));
  await page.route('**/api/personal-finance/**', route => {
    const url = new URL(route.request().url());
    if (url.pathname.endsWith('/status')) return route.fulfill({ json: { status: 'ok' } });
    if (url.pathname.endsWith('/cash')) return route.fulfill({ json: {
      asOf: '2026-12-08', totals: [{ currency: 'BRL', freeBalance: '1000.00', income: '0.00' }],
    } });
    if (url.pathname.endsWith('/projection')) {
      expect(url.searchParams.get('reserveCardSpending')).toBe('true');
      return route.fulfill({ json: { reserveCardSpending: true, totals: [
        { currency: 'BRL', minimum: '1000.00', incomplete: false, plan: { available: '850.00', cardSpending: '150.00' } },
      ] } });
    }
    expect(url.pathname).toBe('/api/personal-finance/calendar');
    return route.fulfill({ json: { selected: { totals: [] }, entries: [], page: 1, pageSize: 50, total: 0, earlierOverdueCount: 0 } });
  });

  await page.goto('/personal-finance');
  const summary = page.getByRole('region', { name: 'BRL', exact: true });
  const spending = summary.locator('dl > div').filter({ hasText: 'Disponível estimado para gastar' });
  await expect(spending.getByText('BRL 850,00', { exact: true })).toBeVisible();
  await expect(spending.getByText('A reservar para o cartão · BRL 150,00')).toBeVisible();
  await expect(summary.locator('dl > div').filter({ hasText: 'Faturas com vencimento no mês' })).toContainText('BRL 0,00');
  await expect(page.getByRole('link', { name: 'Projetar caixa' })).toHaveAttribute('href', '/personal-finance/projection?reserveCardSpending=true');
  await page.getByRole('button', { name: 'Ocultar valores', exact: true }).click();
  await expect(spending.getByText('BRL 850,00', { exact: true })).toHaveCount(0);
});

test('Finanças pessoais compartilha preferências e mantém cores próprias', async ({ page }, info) => {
  let checks = 0;
  await page.route('**/api/**', route => {
    const url = new URL(route.request().url());
    const path = url.pathname;
    if (path === '/api/personal-finance/status') {
      checks++;
      return checks === 1
        ? route.fulfill({ status: 503, json: { status: 'unavailable' } })
        : route.fulfill({ json: { status: 'ok' } });
    }
    if (path === '/api/personal-finance/cash') {
      expect(url.searchParams.get('month')).toBe('2026-12');
      return route.fulfill({ json: { asOf: '2026-12-07', totals: [
        { currency: 'BRL', freeBalance: '2450.00', income: '2000.00' },
        { currency: 'USD', freeBalance: '100.00', income: '0.00' },
      ] } });
    }
    if (path === '/api/personal-finance/projection') return route.fulfill({ json: { totals: [] } });
    if (path === '/api/personal-finance/calendar') {
      expect(Object.fromEntries(url.searchParams)).toEqual({ view: 'Agenda', year: '2026', month: '12', page: '1' });
      return route.fulfill({ json: {
        selected: { totals: [
          { kind: 'DirectPending', currency: 'BRL', amount: '110.00' },
          { kind: 'StatementPending', currency: 'USD', amount: '80.00' },
        ] },
        page: 1, pageSize: 50, total: 1, earlierOverdueCount: 1,
        entries: [
          { id: 'invoice', name: 'Fatura em USD', date: '2026-12-10', overdue: false, amounts: [{ currency: 'USD', amount: '80.00' }],
            link: { page: 'statements', month: '2026-11', cardId: 3 } },
        ],
      } });
    }
    if (path === '/api/personal-finance/expenses') return route.fulfill({ json: { month: '2026-12', today: '2026-12-07', items: [] } });
    if (path === '/api/personal-finance/catalogs') return route.fulfill({ json: {
      accounts: [], cards: [], categories: [{ id: 1, name: 'Serviços', archived: false }],
    } });
    if (path === '/api/portfolios') return route.fulfill({ json: [testPortfolio] });
    if (path.endsWith('/dashboard')) return route.fulfill({ json: testDashboard });
    if (path.endsWith('/history')) {
      return route.fulfill({ json: { portfolio: testPortfolio, months: [], years: [], cashFlows: [] } });
    }
    if (path.endsWith('/income/analysis')) {
      return route.fulfill({ json: { months: [], years: [], convertedMonths: [], convertedYears: [] } });
    }
    if (path.endsWith('/movements')) return route.fulfill({ json: [] });
    throw new Error('Unexpected request: ' + path);
  });

  const dark = info.project.name.endsWith('-escuro');
  const mobile = info.project.name.startsWith('celular');
  const areaSwitcher = page.getByRole('navigation', { name: 'Áreas do aplicativo' });
  const investments = areaSwitcher.getByRole('link', { name: 'Investimentos', exact: true });
  const personalFinance = areaSwitcher.getByRole('link', { name: 'Finanças pessoais', exact: true });
  const themeButton = page.getByRole('button', { name: 'Escolher tema', exact: true });
  const toolbar = page.locator('.app-toolbar');
  const sidebar = page.locator('.sidebar');
  const body = page.locator('body');
  const root = page.locator('html');
  const steelAccent = dark ? 'rgb(172, 199, 225)' : 'rgb(59, 88, 118)';
  const steelSelection = dark ? 'rgb(43, 60, 81)' : 'rgb(232, 239, 247)';
  const sharedMenuSurface = dark ? 'rgb(36, 45, 57)' : 'rgb(245, 247, 250)';

  await page.clock.setFixedTime(new Date('2026-12-07T15:00:00Z'));
  await page.goto('/classifications');
  await expect(investments).toHaveAttribute('aria-current', 'true');
  const sharedNavigation = await toolbar.evaluate(element => getComputedStyle(element).backgroundColor);
  const sharedCanvas = await body.evaluate(element => getComputedStyle(element).backgroundColor);
  await page.getByRole('button', { name: 'Ocultar valores', exact: true }).click();
  await personalFinance.click();

  await expect(page.getByRole('heading', { name: 'Finanças pessoais', exact: true })).toBeVisible();
  await expect(personalFinance).toHaveAttribute('aria-current', 'true');
  await expect(root).toHaveAttribute('data-area', 'personal-finance');
  await expect(toolbar).toHaveCSS('background-color', sharedNavigation);
  await expect(body).toHaveCSS('background-color', sharedCanvas);
  await expect(personalFinance).toHaveCSS('background-color', steelSelection);
  await expect(page.getByRole('link', { name: 'Nova despesa', exact: true })).toHaveCSS('background-color', steelAccent);
  await expect(page.getByRole('link', { name: /Calendário e histórico/ })).toHaveCSS('color', steelAccent);
  await expect(page.getByRole('button', { name: 'Mostrar valores', exact: true })).toHaveAttribute('aria-pressed', 'true');
  await expect(page.getByRole('status')).toHaveText('Base de Finanças pessoais indisponível.');
  await page.getByRole('button', { name: 'Verificar novamente', exact: true }).click();
  await expect(page.getByRole('heading', { name: 'Vencimentos do mês' })).toBeVisible();
  await expect(page.getByText('BRL 2.450,00', { exact: true })).toHaveCount(0);
  await page.getByRole('button', { name: 'Mostrar valores', exact: true }).click();
  await expect(page.getByRole('region', { name: 'BRL', exact: true }).getByText('BRL 2.450,00')).toBeVisible();
  await expect(page.getByRole('region', { name: 'USD', exact: true }).getByText('USD 80,00')).toBeVisible();
  await expect(page.getByRole('link', { name: 'Fatura em USD' })).toHaveAttribute('href', '/personal-finance/statements?cycle=2026-11&cardId=3');
  await page.getByRole('button', { name: 'Ocultar valores', exact: true }).click();
  await page.getByText('Referências dos dados', { exact: true }).click();
  await expect(page.getByRole('status')).toHaveText('Base de Finanças pessoais disponível.');

  if (mobile) await page.getByRole('button', { name: 'Abrir menu', exact: true }).click();
  await expect(sidebar).toBeVisible();
  await expect(sidebar).toHaveCSS('background-color', sharedNavigation);
  const overview = page.getByRole('navigation', { name: 'Finanças pessoais', exact: true }).getByRole('link', { name: 'Visão geral' });
  await expect(overview).toHaveAttribute('aria-current', 'page');
  await expect(overview).toHaveCSS('background-color', steelAccent);
  await expect(page.getByRole('navigation', { name: 'Investimentos e cadastros' })).toHaveCount(0);
  if (mobile) await page.getByRole('button', { name: 'Recolher menu', exact: true }).click();

  await themeButton.click();
  const themeMenu = page.getByRole('menu');
  await expect(themeMenu).toHaveCSS('background-color', sharedMenuSurface);
  await expect(page.getByRole('link', { name: /Calendário e histórico/ })).toHaveCSS('color', steelAccent);
  await themeMenu.getByRole('menuitem', { name: dark ? /^Claro/ : /^Escuro/ }).click();
  await expect(root).toHaveAttribute('data-theme', dark ? 'light' : 'dark');
  await themeButton.click();
  await themeMenu.getByRole('menuitem', { name: /^Sistema/ }).click();
  await expect(root).toHaveAttribute('data-theme', dark ? 'dark' : 'light');
  await expect(themeMenu).toBeHidden();

  if (mobile) await page.setViewportSize({ width: 320, height: 700 });
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
  await page.screenshot({ path: info.outputPath('personal-finance.png'), animations: 'disabled' });
  await page.reload();
  await expect(personalFinance).toHaveAttribute('aria-current', 'true');
  await expect(root).toHaveAttribute('data-area', 'personal-finance');

  await investments.click();
  await expect(page).toHaveURL(/\/dashboard$/);
  await expect(investments).toHaveAttribute('aria-current', 'true');
  await expect(root).not.toHaveAttribute('data-area', 'personal-finance');
  await expect(toolbar).toHaveCSS('background-color', sharedNavigation);
  await expect(page.getByRole('button', { name: 'Mostrar valores', exact: true })).toHaveAttribute('aria-pressed', 'true');
  await themeButton.click();
  await expect(themeMenu).toHaveCSS('background-color', sharedMenuSurface);
  await page.keyboard.press('Escape');

  await page.goBack();
  await expect(personalFinance).toHaveAttribute('aria-current', 'true');
  await expect(root).toHaveAttribute('data-area', 'personal-finance');
  await page.getByRole('link', { name: 'Nova despesa', exact: true }).click();
  await expect(page.getByRole('dialog', { name: 'Nova despesa' })).toBeVisible();
});

test('os cadastros pessoais enviam valores com precisão e separam benefícios e arquivados', async ({ page }, info) => {
  const accounts: object[] = [];
  const cards: object[] = [];
  const categories: { id: number; name: string; archived: boolean }[] = [];
  await page.route('**/api/personal-finance/**', route => {
    const path = new URL(route.request().url()).pathname;
    if (path.endsWith('/status')) return route.fulfill({ json: { status: 'ok' } });
    if (path.endsWith('/cash')) return route.fulfill({ json: { asOf: '2026-12-07', totals: [] } });
    if (path.endsWith('/projection')) return route.fulfill({ json: { totals: [] } });
    if (path.endsWith('/calendar')) return route.fulfill({ json: { selected: { totals: [] }, entries: [], page: 1, pageSize: 50, total: 0, earlierOverdueCount: 0 } });
    if (path.endsWith('/catalogs')) return route.fulfill({ json: { accounts, cards, categories } });
    if (path.endsWith('/accounts')) {
      const account = route.request().postDataJSON();
      expect(account).toMatchObject({ name: 'Conta da casa', kind: 'Bank', currency: 'BRL', openingBalance: '1234.56' });
      const saved = { ...account, id: 1, archived: false, restricted: false };
      accounts.push(saved);
      return route.fulfill({ json: saved });
    }
    if (path.endsWith('/cards')) {
      const card = route.request().postDataJSON();
      expect(card).toMatchObject({ name: 'Cartão flexível', kind: 'Benefit', benefits: [
        { purpose: 'Alimentação', openingBalance: '200.00' }, { purpose: 'Refeição', openingBalance: '150.00' },
      ] });
      for (const [index, benefit] of card.benefits.entries()) {
        accounts.push({ ...benefit, name: benefit.purpose, id: 2 + index, kind: 'Benefit', currency: 'BRL', restricted: true });
      }
      const saved = { ...card, id: 1, accountId: null, archived: false, benefits: [
        { id: 1, accountId: 2, acceptance: 'Mercados' }, { id: 2, accountId: 3, acceptance: null },
      ] };
      cards.push(saved);
      return route.fulfill({ json: saved });
    }
    if (path.endsWith('/categories')) {
      const saved = { ...route.request().postDataJSON(), id: 1, archived: false };
      categories.push(saved);
      return route.fulfill({ json: saved });
    }
    if (path.endsWith('/categories/1/archive')) {
      categories[0].archived = true;
      return route.fulfill({ status: 204 });
    }
    throw new Error('Unexpected request: ' + path);
  });

  await page.goto('/personal-finance');
  await page.getByRole('link', { name: 'Contas, cartões e categorias' }).click();
  await page.getByRole('link', { name: 'Gerenciar contas' }).click();
  await page.getByRole('button', { name: 'Nova conta' }).click();
  const editor = page.getByRole('dialog');
  await editor.getByLabel('Nome', { exact: true }).fill('Conta da casa');
  await editor.getByLabel('Saldo inicial', { exact: true }).fill('1.234,56');
  await editor.getByRole('button', { name: 'Salvar', exact: true }).click();
  await expect(page.getByText('Saldo inicial BRL 1.234,56', { exact: false })).toBeVisible();

  await page.getByRole('button', { name: 'Ocultar valores' }).click();
  await expect(page.getByText('Saldo inicial BRL 1.234,56', { exact: false })).toHaveCount(0);
  await page.getByRole('button', { name: 'Editar Conta da casa' }).click();
  await expect(editor.getByLabel('Saldo inicial')).toHaveAttribute('type', 'password');
  await editor.getByRole('button', { name: 'Cancelar', exact: true }).click();
  await page.getByRole('button', { name: 'Mostrar valores' }).click();

  await page.getByRole('link', { name: /Voltar para Cadastros/ }).click();
  await page.getByRole('link', { name: 'Gerenciar cartões' }).click();
  await page.getByRole('button', { name: 'Novo cartão' }).click();
  await editor.getByLabel('Apelido').fill('Cartão flexível');
  await editor.getByLabel('Tipo de cartão').selectOption('Benefit');
  const food = editor.getByRole('group', { name: 'Saldo de benefício 1', exact: true });
  await food.getByLabel('Finalidade').fill('Alimentação');
  await food.getByLabel('Aceitação (opcional)').fill('Mercados');
  await food.getByLabel('Saldo inicial').fill('200,00');
  await editor.getByRole('button', { name: 'Adicionar saldo' }).click();
  const meals = editor.getByRole('group', { name: 'Saldo de benefício 2', exact: true });
  await meals.getByLabel('Finalidade').fill('Refeição');
  await meals.getByLabel('Saldo inicial').fill('150,00');
  await editor.getByRole('button', { name: 'Salvar', exact: true }).click();
  await expect(page.getByText('Refeição · BRL 150,00')).toBeVisible();
  await page.getByRole('link', { name: /Voltar para Cadastros/ }).click();
  await page.getByRole('link', { name: 'Gerenciar contas' }).click();
  await expect(page.getByText('Benefício · BRL · Saldo restrito')).toHaveCount(2);
  await page.screenshot({ path: info.outputPath('cadastros-financas-pessoais.png'), animations: 'disabled' });

  await page.getByRole('link', { name: /Voltar para Cadastros/ }).click();
  await page.getByRole('link', { name: 'Gerenciar categorias' }).click();
  await page.getByRole('button', { name: 'Nova categoria' }).click();
  await editor.getByLabel('Nome', { exact: true }).fill('Supermercado');
  await editor.getByRole('button', { name: 'Salvar', exact: true }).click();
  await expect(editor).toBeHidden();
  await expect(page.getByRole('row', { name: /Supermercado/ })).toBeVisible();
  const search = page.getByRole('searchbox', { name: 'Buscar cadastro' });
  await search.fill('Inexistente');
  await expect(page.getByText('Nenhum cadastro corresponde aos filtros.')).toBeVisible();
  await search.fill('super');
  await page.getByRole('button', { name: 'Arquivar Supermercado' }).click();
  await editor.getByRole('button', { name: 'Confirmar arquivamento' }).click();
  await expect(page.getByText('Cadastro arquivado.')).toBeVisible();
  await expect(page.getByText('Supermercado', { exact: true })).toHaveCount(0);
  await page.getByLabel('Mostrar arquivados').check();
  await expect(page.getByText('Supermercado', { exact: true })).toBeVisible();
  await expect(page.getByText('Arquivada', { exact: true })).toBeVisible();
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
});

test('movimentação em duas moedas mantém a mesma solicitação ao tentar novamente', async ({ page }) => {
  const date = '2026-07-05';
  const accounts = [
    { id: 1, name: 'Conta BR', kind: 'Bank', currency: 'BRL', openingDate: '2026-07-01', restricted: false, archived: false, balance: '1000.00', negative: false },
    { id: 2, name: 'Conta USD', kind: 'Bank', currency: 'USD', openingDate: '2026-07-01', restricted: false, archived: false, balance: '20.00', negative: false },
    { id: 3, name: 'Alimentação', kind: 'Benefit', currency: 'BRL', openingDate: '2026-07-01', restricted: true, archived: false, balance: '40.00', negative: false },
  ];
  const totals = [
    { currency: 'BRL', freeBalance: '1000.00', restrictedBalance: '40.00', income: '0.00', investmentWithdrawals: '0.00', investmentAllocations: '0.00' },
    { currency: 'USD', freeBalance: '20.00', restrictedBalance: '0.00', income: '0.00', investmentWithdrawals: '0.00', investmentAllocations: '0.00' },
  ];
  const movements: object[] = [];
  let firstRequestId: string | undefined;
  await page.route('**/api/personal-finance/**', route => {
    const url = new URL(route.request().url());
    if (url.pathname.endsWith('/cash')) {
      const month = url.searchParams.get('month');
      return route.fulfill({ json: { asOf: '2026-12-02', month, accounts, totals, movements: month === '2026-07' ? movements : [] } });
    }
    if (url.pathname.endsWith('/cash/movements')) {
      const input = route.request().postDataJSON();
      expect(input).toMatchObject({ kind: 'Transfer', date, sourceAccountId: 1, destinationAccountId: 2,
        amount: '1200.00', receivedAmount: '240.00' });
      if (!firstRequestId) {
        firstRequestId = input.requestId;
        return route.fulfill({ status: 503, json: { detail: 'Tente novamente.' } });
      }
      expect(input.requestId).toBe(firstRequestId);
      const saved = { id: 1, kind: input.kind, date, description: 'Câmbio', sourceAccountId: 1, sourceCurrency: 'BRL',
        sourceAmount: '1200.00', destinationAccountId: 2, destinationCurrency: 'USD', destinationAmount: '240.00',
        balanceBefore: null, observedBalance: null };
      accounts[0].balance = totals[0].freeBalance = '-200.00';
      accounts[0].negative = true;
      accounts[1].balance = totals[1].freeBalance = '260.00';
      movements.push(saved);
      return route.fulfill({ json: saved });
    }
    throw new Error('Unexpected request: ' + url.pathname);
  });

  await page.goto('/personal-finance/cash');
  await page.getByRole('button', { name: 'Nova movimentação' }).click();
  const editor = page.getByRole('dialog');
  await editor.getByLabel('Tipo de movimentação').selectOption('Transfer');
  const origin = editor.getByLabel('Conta de origem');
  await expect(origin.locator('option', { hasText: 'Alimentação' })).toHaveCount(0);
  await origin.selectOption({ label: 'Conta BR · BRL' });
  await editor.getByLabel('Conta de destino').selectOption({ label: 'Conta USD · USD' });
  await editor.getByLabel('Data efetiva').fill(date);
  await editor.getByLabel('Valor enviado BRL').fill('1.200,00');
  await editor.getByLabel('Valor recebido USD').fill('240,00');
  await editor.getByRole('button', { name: 'Registrar', exact: true }).click();
  await expect(editor.getByRole('alert')).toHaveText('Tente novamente.');
  await editor.getByRole('button', { name: 'Registrar', exact: true }).click();
  await expect(editor).toHaveCount(0);
  await expect(page.getByLabel('Mês', { exact: true })).toHaveValue('2026-07');
  await expect(page.getByText('Origem: Conta BR · BRL 1.200,00')).toBeVisible();
  await expect(page.getByText('Destino: Conta USD · USD 240,00')).toBeVisible();
  await expect(page.getByText('Saldo negativo', { exact: true })).toBeVisible();
  await page.getByRole('button', { name: 'Ocultar valores' }).click();
  await expect(page.getByText('Saldo negativo', { exact: true })).toHaveCount(0);
  await expect(page.getByText('Destino: Conta USD · USD 240,00')).toHaveCount(0);
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
});

test('despesa parcelada exibe centavos, pagamento parcial e devolução vinculada', async ({ page }) => {
  const date = '2026-12-04';
  await page.clock.setFixedTime(new Date(date + 'T12:00:00Z'));
  const id = 'c0b2fcf3-d97d-4d6f-86cd-ce8988b10d55';
  const base = { id, position: 0, kind: 'Installments', name: 'Manutenção', categoryId: 1, currency: 'BRL',
    amount: '33.34', competence: date, due: date, accountId: 1, cardId: null, credit: false, count: 3,
    status: 'Pending', paid: '0.00', returned: '0.00', pending: '33.34', overdue: false, estimated: false,
    forReview: false, merchant: null, notes: null, realized: false, settlements: [] as object[] };
  let expense: typeof base | null = null;
  await page.route('**/api/personal-finance/**', route => {
    const path = new URL(route.request().url()).pathname;
    if (path.endsWith('/catalogs')) return route.fulfill({ json: { accounts: [
      { id: 1, name: 'Conta livre', currency: 'BRL', restricted: false, archived: false },
    ], cards: [], categories: [{ id: 1, name: 'Casa', archived: false }] } });
    if (path.endsWith('/expenses') && route.request().method() === 'GET')
      return route.fulfill({ json: { month: '2026-12', today: date, items: expense ? [expense] : [] } });
    if (path.endsWith('/expenses')) {
      expect(route.request().postDataJSON()).toMatchObject({ kind: 'Installments', amount: '100.00', count: 3, accountId: 1 });
      expense = { ...base };
      return route.fulfill({ json: { id, installments: [base, { ...base, position: 1, amount: '33.33', due: '2027-01-04' },
        { ...base, position: 2, amount: '33.33', due: '2027-02-04' }] } });
    }
    if (path.endsWith('/settlements')) {
      const input = route.request().postDataJSON();
      if (input.kind === 'Payment') {
        expect(input).toMatchObject({ accountId: 1, amount: '10.00', date });
        const payment = { ...input, id: 1 };
        expense = { ...base, status: 'Partial', paid: '10.00', pending: '23.34', realized: true, settlements: [payment] };
        return route.fulfill({ json: payment });
      }
      expect(input).toMatchObject({ kind: 'Refund', originalId: 1, amount: '3.00', accountId: 1, date });
      const refund = { ...input, id: 2 };
      expense = { ...expense!, returned: '3.00', settlements: [...expense!.settlements, refund] };
      return route.fulfill({ json: refund });
    }
    throw new Error('Unexpected request: ' + path);
  });

  await page.goto('/personal-finance/expenses');
  await page.getByRole('button', { name: 'Nova despesa', exact: true }).click();
  const editor = page.getByRole('dialog');
  await editor.getByLabel('Descrição', { exact: true }).fill('Manutenção');
  await editor.getByRole('combobox', { name: 'Tipo de despesa', exact: true }).selectOption('Installments');
  await editor.getByRole('combobox', { name: 'Categoria', exact: true }).selectOption({ label: 'Casa' });
  await editor.getByRole('combobox', { name: 'Conta prevista (opcional)', exact: true }).selectOption({ label: 'Conta livre · BRL' });
  await editor.getByLabel('Valor total', { exact: true }).fill('100,00');
  await editor.getByLabel('Número de parcelas', { exact: true }).fill('3');
  await editor.getByRole('button', { name: 'Salvar', exact: true }).click();
  await expect(page.getByText('Parcela 2 de 3 · 04/01/2027 · BRL 33,33', { exact: true })).toBeVisible();

  await page.getByRole('button', { name: 'Registrar pagamento', exact: true }).click();
  await editor.getByLabel('Valor efetivo', { exact: true }).fill('10,00');
  await editor.getByRole('button', { name: 'Salvar', exact: true }).click();
  await expect(page.getByText('Parcialmente paga')).toBeVisible();
  await page.getByText('Realizações (1)', { exact: true }).click();
  await page.getByRole('button', { name: 'Registrar devolução', exact: true }).click();
  await editor.getByLabel('Valor efetivo', { exact: true }).fill('3,00');
  await editor.getByRole('button', { name: 'Salvar', exact: true }).click();
  await page.getByText('Realizações (2)', { exact: true }).click();
  await expect(page.getByText('Reembolso · BRL 3,00', { exact: true })).toBeVisible();
  await expect(page.getByText('Falta BRL 23,34', { exact: false })).toBeVisible();
  await page.getByRole('button', { name: 'Ocultar valores' }).click();
  await expect(page.getByText('Reembolso · BRL 3,00', { exact: true })).toHaveCount(0);
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
});

test('fatura em USD confere total oficial e registra pagamento em BRL', async ({ page }) => {
  await page.clock.setFixedTime(new Date('2026-12-07T12:00:00Z'));
  const cycle = '2026-12';
  let row = {
    cardId: 1, cardName: 'Cartão Viagem', currency: 'USD', cycle, saved: false, closingDate: '2026-12-20',
    dueDate: '2027-01-05', today: '2026-12-07', plannedAccountId: 1, plannedAccountCurrency: 'BRL',
    total: '100.00', officialTotal: null as string | null, difference: null as string | null, paid: '0.00', balance: '100.00',
    forecastCharges: '0.00', forecastBalance: '100.00', creditFromPrevious: '0.00', creditForNext: '0.00', forecastCreditForNext: '0.00',
    accountForecast: null as string | null, equivalent: null as string | null, missingEquivalent: true, overdue: false,
    lines: [{ expenseId: 'ccb08308-5913-4a33-a142-256c16ed0e3c', position: 0, creditRequestId: null, name: 'Compra anterior',
      kind: 'Purchase', date: '2026-12-04', competence: '2026-12-04', amount: '100.00', suggestedCycle: cycle, installments: null, assigned: false }],
    adjustments: [] as object[], payments: [] as object[], openStatements: [{ cycle, dueDate: '2027-01-05', balance: '100.00', overdue: false, partial: false }],
  };
  await page.route('**/api/personal-finance/**', route => {
    const url = new URL(route.request().url());
    if (url.pathname.endsWith('/catalogs')) return route.fulfill({ json: {
      cards: [{ id: 1, name: 'Cartão Viagem', kind: 'Credit', currency: 'USD', archived: false }],
      accounts: [{ id: 1, name: 'Conta principal', currency: 'BRL', restricted: false, archived: false }],
    } });
    if (url.pathname.endsWith('/statements')) return route.fulfill({ json: row });
    if (url.pathname.endsWith('/generate')) row = { ...row, saved: true };
    else if (url.pathname.endsWith('/settings')) {
      expect(route.request().postDataJSON()).toMatchObject({ officialTotal: '103.00', plannedAccountId: 1 });
      row = { ...row, officialTotal: '103.00', difference: '3.00' };
    } else if (url.pathname.endsWith('/equivalent')) {
      expect(route.request().postDataJSON()).toEqual({ amount: '550.00', statementBalance: '100.00' });
      row = { ...row, accountForecast: '550.00', equivalent: '550.00', missingEquivalent: false };
    } else if (url.pathname.endsWith('/payments')) {
      expect(route.request().postDataJSON()).toMatchObject({ accountId: 1, amount: '40.00', accountAmount: '220.00', date: '2026-12-07' });
      row = { ...row, paid: '40.00', balance: '60.00', forecastBalance: '60.00', accountForecast: null, equivalent: null,
        missingEquivalent: true, payments: [{ id: 2, accountId: 1, date: '2026-12-07', amount: '40.00', currency: 'USD',
          accountAmount: '220.00', accountCurrency: 'BRL', notes: null }] };
    } else throw new Error('Unexpected request: ' + url.pathname);
    return route.fulfill({ json: row });
  });

  await page.goto('/personal-finance/statements?cardId=1&cycle=2026-12');
  await expect(page.getByRole('heading', { name: 'Cartão Viagem · 12/2026' })).toBeVisible();
  await expect(page.getByText('Compra anterior', { exact: true })).toBeVisible();
  await page.getByRole('button', { name: 'Gerar fatura' }).click();
  await page.getByRole('button', { name: 'Datas e conferência' }).click();
  const editor = page.getByRole('dialog');
  await editor.getByLabel('Total oficial em USD (opcional)').fill('103,00');
  await editor.getByRole('button', { name: 'Salvar', exact: true }).click();
  await expect(page.getByText('USD 3,00', { exact: true })).toBeVisible();

  await page.getByRole('button', { name: 'Informar equivalente' }).click();
  await editor.getByLabel('Valor equivalente em BRL').fill('550,00');
  await editor.getByRole('button', { name: 'Salvar', exact: true }).click();
  await expect(page.getByText('BRL 550,00', { exact: true })).toBeVisible();

  await page.getByRole('button', { name: 'Registrar pagamento' }).click();
  await editor.getByLabel('Valor quitado em USD').fill('40,00');
  await editor.getByLabel('Valor debitado em BRL').fill('220,00');
  await editor.getByRole('button', { name: 'Salvar', exact: true }).click();
  await expect(page.getByText('Debitado da conta: BRL 220,00', { exact: true })).toBeVisible();
  await expect(page.getByText('Saldo pendente', { exact: true }).locator('..')).toContainText('USD 60,00');
  await expect(page.getByText('Informe o equivalente na moeda da conta', { exact: false })).toBeVisible();
  await page.getByRole('button', { name: 'Ocultar valores' }).click();
  await expect(page.getByText('Debitado da conta: BRL 220,00', { exact: true })).toHaveCount(0);
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
});
