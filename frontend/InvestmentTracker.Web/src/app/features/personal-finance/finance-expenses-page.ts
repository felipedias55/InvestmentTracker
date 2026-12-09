import { HttpClient } from '@angular/common/http';
import { NgTemplateOutlet } from '@angular/common';
import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { forkJoin, Observable, Subscription } from 'rxjs';
import { formatBrazilianNumber } from '../../core/brazilian-number';
import { createRequestId } from '../../core/request-id';
import { apiError } from '../../core/services/api-error';
import { ValuePrivacy } from '../../core/value-privacy';
import { EditPanel } from '../../shared/edit-panel';
import { UnsavedForm } from '../../shared/unsaved-changes';
import { financeAmount, financeDate, financeMoney, financeMonth, financeToday } from './finance-format';

const api = '/api/personal-finance';
const endpoint = api + '/expenses';
type ExpenseKind = 'Single' | 'Installments' | 'Recurring';
type EventKind = 'Payment' | 'Refund' | 'Reversal' | 'CardCharge' | 'CardCredit';
type SeriesAction = 'Reschedule' | 'Reprice' | 'Pause' | 'Cancel';
type ExpenseStatus = 'Pending' | 'Partial' | 'Paid' | 'Confirmed' | 'Paused' | 'Cancelled';
interface CatalogEntry { id: number; name: string; archived: boolean }
interface Account extends CatalogEntry { currency: string; restricted: boolean }
interface Card extends CatalogEntry { currency: string; kind: 'Credit' | 'Debit' | 'Prepaid' | 'Benefit'; benefits: { accountId: number }[] }
interface Catalog { accounts: Account[]; cards: Card[]; categories: CatalogEntry[] }
interface Settlement {
  id: number; kind: EventKind; date: string; amount: string; accountId: number | null; originalId: number | null; notes: string | null;
  statement?: { cycle: string; suggestedCycle: string } | null;
}
interface Expense {
  id: string; position: number; kind: ExpenseKind; name: string; categoryId: number; currency: string; amount: string;
  competence: string; due: string; accountId: number | null; cardId: number | null; credit: boolean; count: number | null;
  status: ExpenseStatus; paid: string; returned: string; pending: string; overdue: boolean; estimated: boolean;
  forReview: boolean; merchant: string | null; notes: string | null; realized: boolean; settlements: Settlement[];
}
interface ExpenseMonth { month: string; today: string; items: Expense[] }
interface ExpenseCreated { id: string; installments: Expense[] }
interface Preserved { position: number; competence: string; fields: string }
type Editor = { mode: 'create' } | { mode: 'edit'; expense: Expense } | { mode: 'series'; expense: Expense }
  | { mode: 'event'; expense: Expense; settlement?: Settlement; original?: Settlement };

@Component({
  selector: 'app-finance-expenses-page',
  imports: [RouterLink, ReactiveFormsModule, MatButtonModule, EditPanel, UnsavedForm, NgTemplateOutlet],
  templateUrl: './finance-expenses-page.html',
  styleUrls: ['./finance-cash-page.css', './finance-expenses-page.css'],
})
export class FinanceExpensesPage {
  private readonly http = inject(HttpClient);
  private readonly destroyRef = inject(DestroyRef);
  private readonly fb = inject(NonNullableFormBuilder);
  private attempt?: { content: string; id: string };
  private monthRequest?: Subscription;
  private openOnLoad = false;
  readonly privacy = inject(ValuePrivacy);
  readonly date = financeToday;
  readonly displayDate = financeDate;
  readonly month = signal(financeToday().slice(0, 7));
  readonly catalog = signal<Catalog>({ accounts: [], cards: [], categories: [] });
  readonly expenses = signal<Expense[]>([]);
  readonly showEnded = signal(false);
  readonly monthBy = signal<'competence' | 'due'>('competence');
  readonly calendarSelection = signal<{ id: string; position: number } | null>(null);
  readonly listed = computed(() => {
    const selection = this.calendarSelection();
    return this.expenses().filter(row => selection ? row.id === selection.id && row.position === selection.position
      : this.showEnded() || !['Paused', 'Cancelled'].includes(row.status));
  });
  readonly monthRows = computed(() => this.calendarSelection() ? this.listed() : this.listed().filter(row =>
    row[this.monthBy()].startsWith(this.month() + '-')));
  readonly overdueRows = computed(() => this.calendarSelection() || !this.date().startsWith(this.month() + '-') ? []
    : this.listed().filter(row => row.overdue && !row[this.monthBy()].startsWith(this.month() + '-')));
  readonly categories = computed(() => this.catalog().categories.filter(row => !row.archived));
  readonly cards = computed(() => this.catalog().cards.filter(row => !row.archived));
  readonly loading = signal(false);
  readonly busy = signal(false);
  readonly loadError = signal('');
  readonly formError = signal('');
  readonly pageError = signal('');
  readonly notice = signal('');
  readonly statementLink = signal<{ cardId: number; cycle: string } | null>(null);
  readonly installmentPreview = signal<Expense[]>([]);
  readonly editor = signal<Editor | null>(null);
  readonly preserved = signal<Preserved[] | null>(null);
  readonly statusLabels: Record<ExpenseStatus, string> = {
    Pending: 'Pendente', Partial: 'Parcialmente paga', Paid: 'Paga', Confirmed: 'Confirmada no cartão',
    Paused: 'Pausada', Cancelled: 'Cancelada',
  };
  readonly eventLabels: Record<EventKind, string> = {
    Payment: 'Pagamento', Refund: 'Reembolso', Reversal: 'Estorno em conta', CardCharge: 'Cobrança confirmada', CardCredit: 'Estorno no cartão',
  };
  readonly form = this.fb.group({
    kind: this.fb.control<ExpenseKind>('Single'), name: '', merchant: '', notes: '', forReview: false, estimated: false,
    categoryId: new FormControl<number | null>(null), cardId: new FormControl<number | null>(null), accountId: new FormControl<number | null>(null),
    currency: 'BRL', amount: '', competence: financeToday(), due: financeToday(),
    count: new FormControl<number | null>(null), intervalMonths: this.fb.control<number | null>(1), endCompetence: '',
    eventKind: this.fb.control<EventKind>('Payment'), effective: financeToday(),
    seriesAction: this.fb.control<SeriesAction>('Reschedule'), resume: '',
  });

  constructor() {
    const params = inject(ActivatedRoute).snapshot.queryParamMap;
    this.openOnLoad = params.get('new') === '1';
    const month = params.get('month');
    const id = params.get('expenseId');
    const position = params.get('position');
    if (month && /^\d{4}-(0[1-9]|1[0-2])$/.test(month) && !month.startsWith('0000')) this.month.set(month);
    if (id && position !== null && /^\d+$/.test(position)) this.calendarSelection.set({ id, position: Number(position) });
    this.load();
  }

  load() {
    this.monthRequest?.unsubscribe();
    this.loading.set(true);
    this.loadError.set('');
    this.monthRequest = forkJoin({
      month: this.http.get<ExpenseMonth>(endpoint, { params: { month: this.month() }, timeout: 10_000 }),
      catalog: this.http.get<Catalog>(api + '/catalogs', { timeout: 10_000 }),
    }).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: ({ month, catalog }) => {
        this.catalog.set(catalog);
        this.expenses.set(month.items);
        this.loading.set(false);
        if (this.openOnLoad && this.categories().length) {
          this.openOnLoad = false;
          this.create();
        }
      },
      error: error => { this.loadError.set(apiError(error)); this.loading.set(false); },
    });
  }

  selectMonth(value: string) {
    if (!/^\d{4}-(0[1-9]|1[0-2])$/.test(value) || value.startsWith('0000') || value === this.month()) return;
    this.calendarSelection.set(null);
    this.month.set(value);
    this.load();
  }

  create() {
    const today = financeToday();
    const base = this.month() === today.slice(0, 7) ? today : this.month() + '-01';
    this.open({ mode: 'create' });
    this.form.patchValue({ competence: base, due: base });
  }

  edit(expense: Expense) {
    this.open({ mode: 'edit', expense });
    this.form.patchValue({ categoryId: expense.categoryId, amount: formatBrazilianNumber(expense.amount),
      competence: expense.competence, due: expense.due, estimated: expense.estimated, forReview: expense.forReview });
  }

  series(expense: Expense) {
    this.open({ mode: 'series', expense });
    this.preserved.set(null);
    this.form.patchValue({ amount: formatBrazilianNumber(expense.amount), due: expense.due });
    const editor = this.editor();
    this.http.get<Preserved[]>(this.path(expense) + '/series').pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: rows => { if (this.editor() === editor) this.preserved.set(rows); },
      error: error => { if (this.editor() === editor) this.formError.set(apiError(error)); },
    });
  }

  record(expense: Expense, original?: Settlement, settlement?: Settlement) {
    this.open({ mode: 'event', expense, original, settlement });
    const kind = settlement?.kind ?? (original ? original.kind === 'CardCharge' ? 'CardCredit' : 'Refund'
      : expense.credit ? 'CardCharge' : 'Payment');
    const today = financeToday();
    const scheduled = expense.due <= today ? expense.due : today;
    this.form.patchValue({
      eventKind: kind, effective: settlement?.date ?? (original ? today : scheduled),
      amount: settlement ? formatBrazilianNumber(settlement.amount) : original ? '' : formatBrazilianNumber(expense.pending),
      accountId: settlement?.accountId ?? original?.accountId ?? expense.accountId, notes: settlement?.notes ?? '',
    });
  }

  private open(editor: Editor) {
    const today = financeToday();
    this.form.reset({ kind: 'Single', currency: 'BRL', intervalMonths: 1, eventKind: 'Payment',
      effective: today, competence: today, due: today, seriesAction: 'Reschedule' });
    this.attempt = undefined;
    this.pageError.set('');
    this.formError.set('');
    this.installmentPreview.set([]);
    this.notice.set('');
    this.statementLink.set(null);
    this.editor.set(editor);
  }

  close() { this.editor.set(null); }

  get selectedCard() { return this.cards().find(row => row.id === this.form.controls.cardId.value); }
  get currency() { return this.selectedCard?.currency ?? this.form.controls.currency.value; }
  get createAccounts() {
    const card = this.selectedCard;
    return this.catalog().accounts.filter(row => !row.archived && row.currency === this.currency
      && (card ? card.kind === 'Benefit' && card.benefits.some(benefit => benefit.accountId === row.id) : !row.restricted));
  }

  eventAccounts(editor: Extract<Editor, { mode: 'event' }>) {
    const { expense, original, settlement } = editor;
    const originalEntry = original ?? expense.settlements.find(row => row.id === settlement?.originalId);
    const linked = this.catalog().accounts.find(row => row.id === originalEntry?.accountId);
    const preferred = [expense.accountId, originalEntry?.accountId, settlement?.accountId];
    return this.catalog().accounts.filter(row => row.currency === expense.currency && (!row.archived || preferred.includes(row.id))
      && (linked?.restricted ? row.id === linked.id
        : this.form.controls.eventKind.value === 'Payment' && expense.cardId !== null ? row.id === expense.accountId
          : !row.restricted));
  }

  eventOptions(editor: Extract<Editor, { mode: 'event' }>): EventKind[] {
    if (editor.settlement) {
      const original = editor.expense.settlements.find(row => row.id === editor.settlement?.originalId);
      return original?.kind === 'CardCharge' ? ['CardCredit', 'Refund', 'Reversal'] : [editor.settlement.kind];
    }
    if (editor.original?.kind === 'CardCharge') return ['CardCredit', 'Refund', 'Reversal'];
    if (editor.original) return ['Refund', 'Reversal'];
    return [editor.expense.credit ? 'CardCharge' : 'Payment'];
  }

  needsCashAccount(kind: EventKind) { return kind !== 'CardCharge' && kind !== 'CardCredit'; }
  canReturn(row: Settlement) { return row.kind === 'Payment' || row.kind === 'CardCharge'; }
  canPay(expense: Expense) { return expense.status === 'Pending' || expense.status === 'Partial'; }
  clearAccount() { this.form.controls.accountId.setValue(null); }

  cancel(expense: Expense) {
    if (this.busy() || !window.confirm('Cancelar esta ocorrência? O registro ficará disponível na consulta de canceladas.')) return;
    this.busy.set(true);
    this.pageError.set('');
    this.http.post(this.path(expense) + '/cancel', null).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => { this.busy.set(false); this.notice.set('Ocorrência cancelada.'); this.load(); },
      error: error => { this.busy.set(false); this.pageError.set(apiError(error)); },
    });
  }

  save(element: HTMLFormElement) {
    const active = this.editor();
    if (!active || this.busy() || !element.reportValidity()) return;
    let request: Observable<unknown>;
    try { request = this.request(active); }
    catch (error) { this.formError.set(error instanceof Error ? error.message : 'Revise os dados informados.'); return; }
    this.busy.set(true);
    this.formError.set('');
    request.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: result => {
        if (active.mode === 'create') {
          this.installmentPreview.set((result as ExpenseCreated).installments);
          this.month.set(this.form.controls.competence.value.slice(0, 7));
        }
        if (active.mode === 'edit' && this.calendarSelection()) this.month.set((result as Expense).competence.slice(0, 7));
        this.busy.set(false);
        this.close();
        if (active.mode === 'event' && active.expense.cardId !== null && (result as Settlement).statement) {
          const { cycle, suggestedCycle } = (result as Settlement).statement!;
          this.statementLink.set({ cardId: active.expense.cardId, cycle });
          this.notice.set(cycle === suggestedCycle ? 'Lançamento registrado na fatura de ' + financeMonth(cycle) + '.'
            : 'Lançamento mantido na fatura de ' + financeMonth(cycle) + '. A nova data sugere ' + financeMonth(suggestedCycle) + '.');
        } else {
          this.notice.set(active.mode === 'create' ? 'Despesa registrada.' : 'Alteração registrada.');
        }
        this.load();
      },
      error: error => { this.busy.set(false); this.formError.set(apiError(error)); },
    });
  }

  private request(editor: Editor): Observable<unknown> {
    const value = this.form.getRawValue();
    if (editor.mode === 'create' || editor.mode === 'edit') {
      const shared = {
        categoryId: value.categoryId, amount: financeAmount(value.amount, 'Valor'), competence: value.competence,
        due: value.due, estimated: value.estimated, forReview: value.forReview,
      };
      if (!shared.categoryId) throw new Error('Selecione a categoria.');
      if (editor.mode === 'edit') return this.http.put(this.path(editor.expense), shared);
      return this.http.post(endpoint, this.withId({ ...shared, name: value.name, kind: value.kind, currency: this.currency,
        merchant: value.merchant, notes: value.notes,
        cardId: value.cardId, accountId: value.accountId, count: value.count,
        intervalMonths: value.intervalMonths, endCompetence: value.endCompetence || null,
      }), { timeout: 15_000 });
    }

    const path = this.path(editor.expense);
    if (editor.mode === 'series') {
      return this.http.post(path + '/series', { action: value.seriesAction,
        amount: value.seriesAction === 'Reprice' ? financeAmount(value.amount, 'Novo valor') : null,
        resumeOn: value.seriesAction === 'Pause' ? value.resume : null,
        due: value.seriesAction === 'Reschedule' ? value.due : null });
    }
    if (editor.mode !== 'event') throw new Error('Selecione uma ação.');
    const accountId = this.needsCashAccount(value.eventKind) ? value.accountId : null;
    if (this.needsCashAccount(value.eventKind) && !this.eventAccounts(editor).some(row => row.id === accountId))
      throw new Error('Selecione a conta efetiva.');
    const input = this.withId({ kind: value.eventKind, originalId: editor.settlement?.originalId ?? editor.original?.id ?? null,
      accountId, amount: financeAmount(value.amount, 'Valor'), date: value.effective, notes: value.notes });
    const events = path + '/settlements';
    return editor.settlement ? this.http.put(events + '/' + editor.settlement.id, input) : this.http.post(events, input, { timeout: 15_000 });
  }

  private withId<T extends object>(payload: T) {
    const content = JSON.stringify(payload);
    if (this.attempt?.content !== content) this.attempt = { content, id: createRequestId() };
    return { ...payload, requestId: this.attempt.id };
  }

  private path(row: Expense) { return endpoint + '/' + row.id + '/occurrences/' + row.position; }
  statusLabel(status: ExpenseStatus) { return this.statusLabels[status]; }
  eventLabel(kind: EventKind) { return this.eventLabels[kind]; }
  displayMoney(amount: string, currency: string) { return financeMoney(amount, currency, this.privacy.hidden()); }
  categoryName(id: number) { return this.catalog().categories.find(row => row.id === id)?.name ?? 'Categoria'; }
  accountName(id: number | null) { return this.catalog().accounts.find(row => row.id === id)?.name ?? 'Origem a definir'; }
  cardName(id: number) { return this.catalog().cards.find(row => row.id === id)?.name ?? 'Cartão'; }
}
