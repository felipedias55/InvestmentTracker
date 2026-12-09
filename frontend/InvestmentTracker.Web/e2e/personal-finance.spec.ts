import { expect, test, type APIResponse, type Page } from '@playwright/test';

const finance = '/api/personal-finance';

test.use({ actionTimeout: 10_000 });

test('cadastros, despesas e fatura alimentam o calendário e a projeção sem alterar a carteira', async ({ page, request }, info) => {
  const suffix = info.project.name;
  const account = 'Conta pessoal ' + suffix;
  const card = 'Cartão internacional ' + suffix;
  const category = 'Serviços pessoais ' + suffix;
  const bill = 'Assinatura anual ' + suffix;
  const purchase = 'Compra parcelada ' + suffix;

  const { today } = await json<{ today: string }>(await request.get(finance + '/calendar'));
  const currentMonth = today.slice(0, 7);
  const nextMonth = offsetDate(currentMonth + '-01', 32).slice(0, 7);
  const billDue = offsetDate(today, 4);
  const statementDue = today <= currentMonth + '-19' ? currentMonth + '-23' : nextMonth + '-10';
  await page.clock.setFixedTime(new Date(today + 'T15:00:00Z'));

  const portfolio = await json<{ id: number }>(await request.post('/api/portfolios', { data: { name: 'Investimentos FP-11 ' + suffix } }));
  const portfolioPath = '/api/portfolios/' + portfolio.id;
  const currencies = await json<{ id: number; code: string }[]>(await request.get('/api/currencies'));
  const currencyId = currencies.find(row => row.code === 'BRL')?.id;
  expect(currencyId).toBeDefined();
  await expect(await request.post(portfolioPath + '/external-assets', {
    data: { name: 'Reserva de investimentos', currencyId, value: '800.00' },
  })).toBeOK();
  const readPortfolio = () => Promise.all(['', '/external-assets', '/movements'].map(async path =>
    json(await request.get(portfolioPath + path))));
  const portfolioBefore = await readPortfolio();

  const editor = page.getByRole('dialog');
  const save = () => saveFinanceDialog(page);
  const expenseRow = (name: string) => page.getByRole('article').filter({
    has: page.getByRole('heading', { name, exact: true }),
  });

  await test.step('cadastrar a conta em reais, a categoria e o cartão em dólares', async () => {
    await page.goto('/personal-finance/catalogs/accounts');
    await page.getByRole('button', { name: 'Nova conta' }).click();
    await editor.getByLabel('Nome', { exact: true }).fill(account);
    await editor.getByLabel('Saldo inicial', { exact: true }).fill('200,00');
    await editor.getByLabel('Data de abertura').fill(today);
    await save();

    await page.goto('/personal-finance/catalogs/categories');
    await page.getByRole('button', { name: 'Nova categoria' }).click();
    await editor.getByLabel('Nome', { exact: true }).fill(category);
    await save();

    await page.goto('/personal-finance/catalogs/cards');
    await page.getByRole('button', { name: 'Novo cartão' }).click();
    await editor.getByLabel('Apelido').fill(card);
    await editor.getByRole('combobox', { name: 'Tipo de cartão', exact: true }).selectOption('Credit');
    await editor.getByRole('combobox', { name: 'Moeda', exact: true }).selectOption('USD');
    await editor.getByRole('combobox', { name: 'Conta padrão para pagar a fatura (opcional)', exact: true }).selectOption({ label: account + ' · BRL' });
    await editor.getByLabel('Dia de fechamento').fill('20');
    await editor.getByLabel('Dia de vencimento').fill('5');
    await save();
  });

  await test.step('corrigir um vencimento, pagar parcialmente e dividir a compra em centavos', async () => {
    await page.goto('/personal-finance');
    await page.getByRole('link', { name: 'Nova despesa', exact: true }).click();
    await editor.getByLabel('Descrição').fill(bill);
    await editor.getByRole('combobox', { name: 'Tipo de despesa', exact: true }).selectOption('Recurring');
    await editor.getByRole('combobox', { name: 'Categoria', exact: true }).selectOption({ label: category });
    await editor.getByRole('combobox', { name: 'Conta prevista (opcional)', exact: true }).selectOption({ label: account + ' · BRL' });
    await editor.getByLabel('Valor', { exact: true }).fill('25,75');
    await editor.getByLabel('Primeira competência').fill(today);
    await editor.getByLabel('Vencimento', { exact: true }).fill(nextMonth + '-20');
    await editor.getByLabel('Intervalo em meses (12 para anual)').fill('12');
    await save();

    const direct = expenseRow(bill);
    await direct.getByRole('button', { name: 'Corrigir só esta ocorrência' }).click();
    await expect(editor.getByLabel('Vencimento', { exact: true })).toHaveValue(nextMonth + '-20');
    await editor.getByLabel('Vencimento', { exact: true }).fill(billDue);
    await save();
    await expect(direct).toContainText('Vencimento ' + displayDate(billDue));
    await direct.getByRole('button', { name: 'Registrar pagamento' }).click();
    await editor.getByLabel('Valor efetivo').fill('5,25');
    await editor.getByLabel('Data efetiva').fill(today);
    await save();
    await expect(direct).toContainText('Falta BRL 20,50');

    await page.getByRole('button', { name: 'Nova despesa', exact: true }).click();
    await editor.getByLabel('Descrição').fill(purchase);
    await editor.getByRole('combobox', { name: 'Tipo de despesa', exact: true }).selectOption('Installments');
    await editor.getByRole('combobox', { name: 'Categoria', exact: true }).selectOption({ label: category });
    await editor.getByRole('combobox', { name: 'Cartão (opcional)', exact: true }).selectOption({ label: card + ' · USD' });
    await editor.getByLabel('Valor total').fill('100,00');
    await editor.getByLabel('Primeira competência').fill(currentMonth + '-01');
    await editor.getByLabel('Data de cobrança').fill(currentMonth + '-01');
    await editor.getByLabel('Número de parcelas').fill('3');
    await save();
    const distribution = page.getByText('Distribuição das parcelas').locator('..').getByRole('listitem');
    await expect(distribution).toHaveText([/USD 33,34/, /USD 33,33/, /USD 33,33/]);
  });

  const invoiceLink = page.getByRole('link', { name: 'Fatura · ' + card, exact: true });
  await test.step('conferir a fatura prevista no mês de vencimento, antes da confirmação', async () => {
    await page.goto('/personal-finance/calendar');
    await page.getByLabel('Mês do calendário').fill(nextMonth);
    const forecast = page.getByRole('listitem').filter({ has: invoiceLink });
    await expect(forecast).toContainText(displayDate(nextMonth + '-05'));
    await expect(forecast).toContainText('USD 33,34');
  });

  await test.step('confirmar a cobrança, corrigir a data da fatura e pagar parte em reais', async () => {
    await page.goto('/personal-finance/expenses');
    await expenseRow(purchase).getByRole('button', { name: 'Confirmar cobrança' }).click();
    await save();
    await page.getByRole('link', { name: 'Abrir fatura', exact: true }).click();
    await expect(page.getByLabel('Mês de fechamento')).toHaveValue(currentMonth);
    await page.getByRole('button', { name: 'Datas e conferência' }).click();
    await editor.getByLabel('Vencimento', { exact: true }).fill(statementDue);
    await save();

    await page.getByRole('button', { name: 'Registrar pagamento', exact: true }).click();
    await editor.getByRole('combobox', { name: 'Conta de pagamento', exact: true }).selectOption({ label: account + ' · BRL' });
    await editor.getByLabel('Data efetiva').fill(today);
    await editor.getByLabel('Valor quitado em USD').fill('13,34');
    await editor.getByLabel('Valor debitado em BRL').fill('70,00');
    await save();
    await expect(page.getByText('Debitado da conta: BRL 70,00')).toBeVisible();
    await expect(page.getByText('Informe o equivalente na moeda da conta para completar a previsão.')).toBeVisible();
    await page.getByRole('button', { name: 'Informar equivalente' }).click();
    await editor.getByLabel('Valor equivalente em BRL').fill('110,00');
    await save();
  });

  await test.step('reabrir pela agenda corrigida e conferir o saldo da projeção', async () => {
    await page.goto('/personal-finance/calendar');
    if (statementDue.slice(0, 7) !== currentMonth)
      await page.getByLabel('Mês do calendário').fill(statementDue.slice(0, 7));
    const unpaid = page.getByRole('listitem').filter({ has: invoiceLink });
    await expect(unpaid).toContainText(displayDate(statementDue));
    await expect(unpaid).toContainText('USD 20,00');
    await expect(unpaid).toContainText('Valor previsto na conta · BRL 110,00');
    await invoiceLink.click();
    await page.getByRole('link', { name: 'Projetar até o vencimento' }).click();
    const projected = page.getByRole('region', { name: 'Projeção por conta' }).locator('details').filter({ hasText: account });
    await expect(projected.getByText('BRL 124,75', { exact: true })).toBeVisible();
    await expect(projected.getByRole('link', { name: bill, exact: true })).toBeVisible();
    await expect(projected.getByText('Primeiro dia com saldo negativo')).toBeVisible();
    await expect(projected.getByText(/Falta BRL 5,75/)).toContainText(displayDate(statementDue));
  });

  expect(await readPortfolio()).toEqual(portfolioBefore);
});

test('orçamento, reserva vinculada e margem ajustam a disponibilidade da conta', async ({ page, request }, info) => {
  const { today } = await json<{ today: string }>(await request.get(finance + '/calendar'));
  await page.clock.setFixedTime(new Date(today + 'T15:00:00Z'));
  const accountName = 'Conta orçamento ' + info.project.name;
  const categoryName = 'Despesas anuais ' + info.project.name;
  const account = await json<{ id: number }>(await request.post(finance + '/accounts', { data: {
    name: accountName, kind: 'Bank', currency: 'BRL', openingBalance: '1000.00', openingDate: today,
  } }));
  const category = await json<{ id: number }>(await request.post(finance + '/categories', { data: { name: categoryName } }));
  await expect(await request.post(finance + '/expenses', { data: {
    requestId: crypto.randomUUID(), kind: 'Recurring', name: 'Seguro anual ' + info.project.name,
    accountId: account.id, categoryId: category.id, currency: 'BRL', amount: '250.00', competence: today,
    due: offsetDate(today, 7), intervalMonths: 12,
  } })).toBeOK();

  await page.goto('/personal-finance/planning');
  await page.getByRole('combobox', { name: 'Conta', exact: true }).selectOption({ label: accountName + ' · BRL' });
  const editor = page.getByRole('dialog');
  const save = async () => {
    await saveFinanceDialog(page);
    await expect(page.getByRole('button', { name: 'Nova reserva' })).toBeEnabled();
  };

  await page.getByRole('button', { name: 'Novo orçamento' }).click();
  await editor.getByRole('combobox', { name: 'Categoria', exact: true }).selectOption({ label: categoryName });
  await editor.getByLabel('Limite do mês em BRL').fill('400,00');
  await save();
  await expect(page.getByRole('region', { name: 'Orçamento por categoria' }).getByText('BRL 150,00')).toBeVisible();

  await page.getByRole('button', { name: 'Nova reserva' }).click();
  await editor.getByLabel('Nome da reserva').fill('Seguro');
  await editor.getByLabel('Valor da reserva em BRL').fill('250,00');
  await editor.getByRole('combobox', { name: 'Ocorrência vinculada (opcional)', exact: true })
    .selectOption({ label: 'Seguro anual ' + info.project.name + ' · ' + displayDate(today) });
  await save();
  await expect(page.getByText('Saldo reservado hoje BRL 250,00', { exact: false })).toBeVisible();

  await page.getByRole('button', { name: 'Definir margem' }).click();
  await editor.getByLabel('Saldo mínimo em BRL').fill('150,00');
  await save();

  await page.getByRole('link', { name: 'Abrir projeção de caixa' }).click();
  const projection = page.getByRole('region', { name: 'Projeção por conta' }).locator('details').filter({ hasText: accountName });
  const available = projection.locator('dl > div').filter({ hasText: 'Disponibilidade estimada' });
  await expect(available).toContainText('BRL 450,00');
  await expect(projection.locator('dl > div').filter({ hasText: 'Reservas a preservar' })).toContainText('BRL 0,00');
  await page.getByLabel('Valor da saída').fill('460,00');
  await page.getByRole('button', { name: 'Calcular projeção' }).click();
  await expect(page.getByText('A saída compromete a margem de segurança da conta de origem.')).toBeVisible();
  await expect(available).toContainText('BRL -10,00');
});

test('cartão e fatura exibem imagens próprias e recuperam a imagem do cartão ao remover a da fatura', async ({ page, request }, info) => {
  const { today } = await json<{ today: string }>(await request.get(finance + '/calendar'));
  const cardName = 'Cartão com imagem ' + info.project.name;
  await page.clock.setFixedTime(new Date(today + 'T15:00:00Z'));
  await page.goto('/personal-finance/catalogs/cards');

  const image = async (color: string) => {
    const png = await page.evaluate(fill => {
      const canvas = document.createElement('canvas');
      canvas.width = canvas.height = 24;
      const context = canvas.getContext('2d')!;
      context.fillStyle = fill;
      context.fillRect(0, 0, 24, 24);
      return canvas.toDataURL('image/png').split(',')[1];
    }, color);
    return { name: 'identidade.png', mimeType: 'image/png', buffer: Buffer.from(png, 'base64') };
  };
  const cardLogo = await image('#3b5876');
  const invoiceLogo = await image('#742f6e');
  const editor = page.getByRole('dialog');
  const file = editor.locator('input[type="file"]');
  const save = async () => {
    await editor.getByRole('button', { name: 'Salvar', exact: true }).click();
    await expect(editor).toBeHidden();
  };

  await page.getByRole('button', { name: 'Novo cartão' }).click();
  await editor.getByLabel('Apelido').fill(cardName);
  await editor.getByLabel('Dia de fechamento').fill('20');
  await editor.getByLabel('Dia de vencimento').fill('5');
  await file.setInputFiles(cardLogo);
  await expect(editor.locator('app-finance-image img')).toHaveAttribute('src', /^data:image\/png;base64,/);
  const created = page.waitForResponse(response => response.url().endsWith(finance + '/cards') && response.request().method() === 'POST');
  await save();
  const response = await created;
  expect(response.ok()).toBe(true);
  const card = await response.json() as { id: number; imageVersion: string };
  const cardUrl = `${finance}/cards/${card.id}/image?v=${card.imageVersion}`;
  const listed = page.getByRole('row').filter({ hasText: cardName }).locator('app-finance-image img');
  await expect(listed).toHaveAttribute('src', cardUrl);
  await expect(listed).toHaveJSProperty('naturalWidth', 128);

  await page.goto(`/personal-finance/statements?cardId=${card.id}&cycle=${today.slice(0, 7)}`);
  const invoice = page.getByRole('region', { name: new RegExp(cardName) });
  const preview = invoice.locator('app-finance-image img');
  await expect(preview).toHaveAttribute('src', cardUrl);
  await page.getByRole('button', { name: 'Imagem da fatura', exact: true }).click();
  await file.setInputFiles(invoiceLogo);
  await expect(editor.locator('app-finance-image img')).toHaveAttribute('src', /^data:image\/png;base64,/);
  await save();
  await expect(preview).toHaveAttribute('src', /\/statements\/\d+\/\d{4}-\d{2}\/image\?v=/);
  await expect(preview).toHaveJSProperty('naturalWidth', 128);
  await page.reload();
  await expect(preview).toHaveAttribute('src', /\/statements\/\d+\/\d{4}-\d{2}\/image\?v=/);
  await page.getByRole('button', { name: 'Imagem da fatura', exact: true }).click();
  await editor.getByRole('button', { name: 'Remover imagem', exact: true }).click();
  await save();
  await expect(preview).toHaveAttribute('src', cardUrl);
});

async function saveFinanceDialog(page: Page) {
  const response = page.waitForResponse(r => new URL(r.url()).pathname.startsWith(finance + '/') && ['POST', 'PUT', 'PATCH'].includes(r.request().method()));
  await page.getByRole('dialog').getByRole('button', { name: 'Salvar', exact: true }).click();
  const saved = await response;
  expect(saved.ok(), await saved.text()).toBeTruthy();
  await expect(page.getByRole('dialog')).toBeHidden();
}

async function json<T>(response: APIResponse): Promise<T> {
  await expect(response).toBeOK();
  return response.json();
}

function offsetDate(date: string, days: number): string {
  const day = new Date(date + 'T00:00:00Z');
  day.setUTCDate(day.getUTCDate() + days);
  return day.toISOString().slice(0, 10);
}

function displayDate(date: string): string {
  return date.split('-').reverse().join('/');
}
