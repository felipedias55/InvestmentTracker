import { HttpClient } from '@angular/common/http';
import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { Observable } from 'rxjs';
import { formatBrazilianNumber } from '../../core/brazilian-number';
import { createRequestId } from '../../core/request-id';
import { apiError } from '../../core/services/api-error';
import { ValuePrivacy } from '../../core/value-privacy';
import { EditPanel } from '../../shared/edit-panel';
import { UnsavedForm } from '../../shared/unsaved-changes';
import { financeAmount, financeDate, financeMoney, financeMonth, financeToday } from './finance-format';
import { cardImageUrl, FinanceImage, FinanceImageChange, statementImageUrl } from './finance-image';
import { FinanceImagePicker } from './finance-image-picker';

const endpoint = '/api/personal-finance/statements';

interface Card { id: number; name: string; kind: string; currency: string; archived: boolean }
interface Account { id: number; name: string; currency: string; archived: boolean; restricted: boolean }
interface Catalog { cards: Card[]; accounts: Account[] }
interface StatementLine {
  expenseId: string; position: number; creditRequestId: string | null; name: string; kind: 'Purchase' | 'Forecast' | 'CardCredit';
  date: string; competence: string; amount: string; suggestedCycle: string; installments: number | null; assigned: boolean;
}
interface Adjustment { id: number; kind: 'Fee' | 'Credit'; description: string; amount: string }
interface Payment { id: number; accountId: number; date: string; amount: string; currency: string; accountAmount: string; accountCurrency: string; notes: string | null }
interface OpenStatement { cycle: string; dueDate: string; balance: string; overdue: boolean; partial: boolean; includesForecast: boolean; imageVersion?: string | null }
interface Statement {
  cardId: number; cardName: string; currency: string; cycle: string; saved: boolean; closingDate: string; dueDate: string; today: string;
  plannedAccountId: number | null; plannedAccountCurrency: string | null; total: string; officialTotal: string | null; difference: string | null;
  paid: string; balance: string; forecastCharges: string; forecastBalance: string; creditFromPrevious: string; creditForNext: string;
  forecastCreditForNext: string; accountForecast: string | null; equivalent: string | null; missingEquivalent: boolean; overdue: boolean;
  lines: StatementLine[]; adjustments: Adjustment[]; payments: Payment[]; openStatements: OpenStatement[];
  imageVersion?: string | null; cardImageVersion?: string | null;
}
type Editor = { mode: 'settings' } | { mode: 'equivalent' } | { mode: 'move'; line: StatementLine }
  | { mode: 'adjustment'; adjustment?: Adjustment } | { mode: 'payment'; payment?: Payment } | { mode: 'image' };

@Component({
  selector: 'app-finance-statements-page',
  imports: [RouterLink, ReactiveFormsModule, MatButtonModule, EditPanel, UnsavedForm, FinanceImage, FinanceImagePicker],
  templateUrl: './finance-statements-page.html',
  styleUrls: ['./finance-cash-page.css', './finance-statements-page.css'],
})
export class FinanceStatementsPage {
  private readonly http = inject(HttpClient);
  private readonly route = inject(ActivatedRoute);
  private readonly destroyRef = inject(DestroyRef);
  private readonly fb = inject(NonNullableFormBuilder);
  readonly privacy = inject(ValuePrivacy);
  readonly today = financeToday();
  readonly cards = signal<Card[]>([]);
  readonly accounts = signal<Account[]>([]);
  readonly cardId = signal<number | null>(null);
  readonly cycle = signal(this.today.slice(0, 7));
  readonly statement = signal<Statement | null>(null);
  readonly catalogReady = signal(false);
  readonly loading = signal(false);
  readonly busy = signal(false);
  readonly imageBusy = signal(false);
  readonly pageError = signal('');
  readonly formError = signal('');
  readonly notice = signal('');
  readonly editor = signal<Editor | null>(null);
  readonly formatDate = financeDate;
  readonly formatMonth = financeMonth;
  readonly cardImage = cardImageUrl;
  readonly statementImage = statementImageUrl;
  private attempt?: { payload: string; id: string };

  readonly form = this.fb.group({
    closing: '', due: '', accountId: new FormControl<number | null>(null), official: '', equivalent: '',
    destinationCycle: '', kind: this.fb.control<Adjustment['kind']>('Fee'), description: '', amount: '',
    accountAmount: '', date: this.today, notes: '', imageChange: new FormControl<FinanceImageChange | null>(null),
  });

  readonly editorTitle = computed(() => {
    const editor = this.editor();
    switch (editor?.mode) {
      case 'settings': return 'Datas e conferência';
      case 'equivalent': return 'Equivalente para previsão';
      case 'move': return 'Alterar fatura do lançamento';
      case 'adjustment': return editor.adjustment ? 'Corrigir ajuste' : 'Adicionar ajuste';
      case 'payment': return editor.payment ? 'Corrigir pagamento' : 'Registrar pagamento';
      case 'image': return 'Imagem da fatura';
      default: return '';
    }
  });

  constructor() { this.loadCatalog(); }

  loadCatalog() {
    this.loading.set(true);
    this.pageError.set('');
    this.http.get<Catalog>('/api/personal-finance/catalogs', { timeout: 10_000 })
      .pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
        next: catalog => {
          this.accounts.set(catalog.accounts);
          const cards = catalog.cards.filter(row => row.kind === 'Credit');
          this.cards.set(cards);
          const params = this.route.snapshot.queryParamMap;
          const wanted = Number(params.get('cardId'));
          const cycle = params.get('cycle');
          if (cycle && this.validCycle(cycle)) this.cycle.set(cycle);
          this.cardId.set(cards.find(row => row.id === wanted)?.id ?? cards.find(row => !row.archived)?.id ?? cards[0]?.id ?? null);
          this.catalogReady.set(true);
          this.load();
        },
        error: error => { this.loading.set(false); this.pageError.set(apiError(error)); },
      });
  }

  load() {
    const cardId = this.cardId();
    const cycle = this.cycle();
    this.statement.set(null);
    this.pageError.set('');
    if (cardId === null) { this.loading.set(false); return; }
    this.loading.set(true);
    this.http.get<Statement>(endpoint, { params: { cardId, cycle }, timeout: 15_000 })
      .pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
        next: row => {
          if (cardId !== this.cardId() || cycle !== this.cycle()) return;
          this.statement.set(row);
          this.loading.set(false);
        },
        error: error => {
          if (cardId !== this.cardId() || cycle !== this.cycle()) return;
          this.pageError.set(apiError(error));
          this.loading.set(false);
        },
      });
  }

  select(card: string, cycle: string) {
    const cardId = Number(card);
    if (!this.validCycle(cycle) || !this.cards().some(row => row.id === cardId) || this.busy()) return;
    if (cardId === this.cardId() && cycle === this.cycle()) return;
    this.cardId.set(cardId);
    this.cycle.set(cycle);
    this.notice.set('');
    this.load();
  }

  generate() {
    const row = this.statement();
    if (!row || this.busy()) return;
    this.pageError.set('');
    this.send(this.http.post<Statement>(this.path(row) + '/generate', null, { timeout: 15_000 }), 'Fatura gerada.');
  }

  open(editor: Editor) {
    const row = this.statement();
    if (!row) return;
    const payment = editor.mode === 'payment' ? editor.payment : undefined;
    const adjustment = editor.mode === 'adjustment' ? editor.adjustment : undefined;
    this.form.reset({
      closing: row.closingDate, due: row.dueDate, accountId: payment?.accountId ?? row.plannedAccountId,
      official: this.inputMoney(row.officialTotal), equivalent: this.inputMoney(row.equivalent), date: payment?.date ?? this.today,
      amount: this.inputMoney(adjustment?.amount ?? payment?.amount ?? (editor.mode === 'payment' && row.balance !== '0.00' ? row.balance : null)),
      accountAmount: this.inputMoney(payment?.accountAmount ?? null), notes: payment?.notes ?? '',
      description: adjustment?.description ?? '', kind: adjustment?.kind ?? 'Fee',
      destinationCycle: editor.mode === 'move' ? editor.line.suggestedCycle : row.cycle,
    });
    this.attempt = undefined;
    this.imageBusy.set(false);
    this.formError.set('');
    this.editor.set(editor);
  }

  close() { this.editor.set(null); }

  changeImage(change: FinanceImageChange | null) {
    this.form.controls.imageChange.markAsDirty();
    this.form.controls.imageChange.setValue(change);
  }

  get selectedAccount() { return this.accounts().find(row => row.id === this.form.controls.accountId.value); }
  get crossCurrency() { return !!this.selectedAccount && this.selectedAccount.currency !== this.statement()?.currency; }

  get accountOptions() {
    const old = this.editor();
    const planned = this.statement()?.plannedAccountId;
    const paidFrom = old?.mode === 'payment' ? old.payment?.accountId : null;
    return this.accounts().filter(row => !row.restricted && (!row.archived || row.id === planned || row.id === paidFrom));
  }

  save(element: HTMLFormElement) {
    const editor = this.editor();
    const row = this.statement();
    if (!editor || !row || this.busy() || this.imageBusy() ||
        (editor.mode === 'image' && !this.form.controls.imageChange.value) || !element.reportValidity()) return;
    this.formError.set('');
    try {
      const notice = editor.mode === 'move' ? 'Fatura do lançamento atualizada.'
        : editor.mode === 'image' ? 'Imagem da fatura atualizada.' : 'Alteração registrada.';
      this.send(this.request(editor, row), notice, editor);
    } catch (error) { this.formError.set(error instanceof Error ? error.message : 'Revise os dados.'); }
  }

  private request(editor: Editor, row: Statement): Observable<Statement> {
    const value = this.form.getRawValue();
    const path = this.path(row);
    switch (editor.mode) {
      case 'image':
        return this.http.put<Statement>(path + '/image', value.imageChange, { timeout: 15_000 });
      case 'settings':
        return this.http.put<Statement>(path + '/settings', { closingDate: value.closing, dueDate: value.due, plannedAccountId: value.accountId,
          officialTotal: value.official.trim() ? financeAmount(value.official, 'Total oficial') : null });
      case 'equivalent':
        return this.http.put<Statement>(path + '/equivalent', { amount: value.equivalent.trim() ? financeAmount(value.equivalent, 'Equivalente') : null,
          statementBalance: row.forecastBalance });
      case 'move':
        return this.http.put<Statement>(path + '/entries', { expenseId: editor.line.expenseId, position: editor.line.position,
          creditRequestId: editor.line.creditRequestId, destinationCycle: value.destinationCycle });
      case 'adjustment': {
        const payload = this.withId({ kind: value.kind, description: value.description, amount: financeAmount(value.amount, 'Valor') });
        return editor.adjustment ? this.http.put<Statement>(path + '/adjustments/' + editor.adjustment.id, payload)
          : this.http.post<Statement>(path + '/adjustments', payload, { timeout: 15_000 });
      }
      case 'payment': {
        if (!this.selectedAccount) throw new Error('Selecione a conta de pagamento.');
        const payload = this.withId({ accountId: value.accountId, date: value.date, amount: financeAmount(value.amount, 'Valor quitado'),
          accountAmount: this.crossCurrency ? financeAmount(value.accountAmount, 'Valor debitado') : null, notes: value.notes });
        return editor.payment ? this.http.put<Statement>(path + '/payments/' + editor.payment.id, payload)
          : this.http.post<Statement>(path + '/payments', payload, { timeout: 15_000 });
      }
    }
  }

  private send(request: Observable<Statement>, notice: string, editor?: Editor) {
    this.busy.set(true);
    request.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: row => {
        this.busy.set(false);
        this.close();
        this.statement.set(row);
        this.notice.set(notice);
        if (editor?.mode === 'move' && this.form.controls.destinationCycle.value !== row.cycle) {
          this.cycle.set(this.form.controls.destinationCycle.value);
          this.load();
        }
      },
      error: error => {
        this.busy.set(false);
        (editor ? this.formError : this.pageError).set(apiError(error));
      },
    });
  }

  private withId<T extends object>(payload: T) {
    const text = JSON.stringify(payload);
    if (this.attempt?.payload !== text) this.attempt = { payload: text, id: createRequestId() };
    return { ...payload, requestId: this.attempt.id };
  }

  private inputMoney(value: string | null) { return value === null ? '' : formatBrazilianNumber(value); }
  private path(row: Statement) { return endpoint + '/' + row.cardId + '/' + row.cycle; }
  private validCycle(cycle: string) { return /^\d{4}-(0[1-9]|1[0-2])$/.test(cycle) && cycle !== '9999-12'; }
  labelAccount(id: number) { return this.accounts().find(row => row.id === id)?.name ?? 'Conta'; }
  money(value: string, currency: string) { return financeMoney(value, currency, this.privacy.hidden()); }
}
