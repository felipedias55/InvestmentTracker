import { HttpClient } from '@angular/common/http';
import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { createRequestId } from '../../core/request-id';
import { apiError } from '../../core/services/api-error';
import { ValuePrivacy } from '../../core/value-privacy';
import { EditPanel } from '../../shared/edit-panel';
import { UnsavedForm } from '../../shared/unsaved-changes';
import { financeAmount, financeDate, financeMoney, financeToday } from './finance-format';

const endpoint = '/api/personal-finance/cash';
const kinds = {
  Income: 'Receita', Transfer: 'Transferência entre contas', InvestmentAllocation: 'Destinação para investimentos',
  InvestmentWithdrawal: 'Resgate de investimentos', BenefitCredit: 'Crédito de benefício', BalanceAdjustment: 'Conferência de saldo',
} as const;
type MovementKind = keyof typeof kinds;
const expenseKinds = { ExpensePayment: 'Pagamento de despesa', ExpenseRefund: 'Reembolso de despesa',
  ExpenseReversal: 'Estorno de despesa', StatementPayment: 'Pagamento de fatura' } as const;
interface CashAccount {
  id: number; name: string; kind: string; currency: string; openingDate: string;
  restricted: boolean; archived: boolean; balance: string; negative: boolean;
}
interface CashTotals {
  currency: string; freeBalance: string; restrictedBalance: string; income: string;
  investmentWithdrawals: string; investmentAllocations: string;
}
interface Movement {
  id: number; kind: MovementKind | keyof typeof expenseKinds; date: string; description: string | null;
  sourceAccountId: number | null; sourceAmount: string | null; sourceCurrency: string | null;
  destinationAccountId: number | null; destinationAmount: string | null; destinationCurrency: string | null;
  balanceBefore: string | null; observedBalance: string | null;
}
interface Overview { asOf: string; month: string; accounts: CashAccount[]; totals: CashTotals[]; movements: Movement[] }

@Component({
  selector: 'app-finance-cash-page',
  imports: [RouterLink, ReactiveFormsModule, MatButtonModule, EditPanel, UnsavedForm],
  templateUrl: './finance-cash-page.html',
  styleUrl: './finance-cash-page.css',
})
export class FinanceCashPage {
  private readonly http = inject(HttpClient);
  private readonly destroyRef = inject(DestroyRef);
  private readonly fb = inject(NonNullableFormBuilder);
  private attempt?: { content: string; requestId: string };
  readonly privacy = inject(ValuePrivacy);
  readonly kindLabels = { ...kinds, ...expenseKinds };
  readonly formKinds = Object.keys(kinds) as MovementKind[];
  readonly dateLimit = financeToday();
  readonly month = signal(this.dateLimit.slice(0, 7));
  readonly showArchived = signal(false);
  readonly overview = signal<Overview | null>(null);
  readonly accounts = computed(() => this.overview()?.accounts ?? []);
  readonly available = computed(() => this.accounts().filter(account => !account.archived));
  readonly cashAccounts = computed(() => this.available().filter(account => !account.restricted));
  readonly accountNames = computed(() => new Map(this.accounts().map(account => [account.id, account.name])));
  readonly listed = computed(() => this.accounts().filter(account => this.showArchived() || !account.archived));
  readonly loading = signal(false);
  readonly editing = signal(false);
  readonly busy = signal(false);
  readonly notice = signal<Movement | null>(null);
  readonly loadError = signal('');
  readonly formError = signal('');
  readonly displayDate = financeDate;
  readonly form = this.fb.group({
    kind: this.fb.control<MovementKind>('Income'), date: this.dateLimit, description: '',
    sourceId: new FormControl<number | null>(null), destinationId: new FormControl<number | null>(null),
    amount: '', receivedAmount: '', observedBalance: '',
  });

  constructor() {
    const month = inject(ActivatedRoute).snapshot.queryParamMap.get('month');
    if (month && /^\d{4}-(0[1-9]|1[0-2])$/.test(month) && !month.startsWith('0000') && month <= this.month()) this.month.set(month);
    this.load();
  }

  load() {
    this.loading.set(true);
    this.loadError.set('');
    this.http.get<Overview>(endpoint, { params: { month: this.month() }, timeout: 10_000 }).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: result => { this.overview.set(result); this.loading.set(false); },
      error: error => { this.loadError.set(apiError(error)); this.loading.set(false); },
    });
  }

  selectMonth(month: string) {
    if (!/^\d{4}-\d{2}$/.test(month) || month > this.dateLimit.slice(0, 7) || month === this.month()) return;
    this.month.set(month);
    this.load();
  }

  open() {
    this.form.reset({ kind: this.cashAccounts().length ? 'Income' : 'BenefitCredit', date: financeToday() });
    this.attempt = undefined;
    this.formError.set('');
    this.notice.set(null);
    this.editing.set(true);
  }

  close() { this.editing.set(false); }

  changeKind() {
    this.form.patchValue({ sourceId: null, destinationId: null, amount: '', receivedAmount: '', observedBalance: '' });
    this.formError.set('');
  }

  get kind() { return this.form.controls.kind.value; }
  get needsSource() { return this.kind === 'Transfer' || this.kind === 'InvestmentAllocation'; }
  get needsDestination() { return this.kind !== 'InvestmentAllocation'; }
  get source() { return this.available().find(account => account.id === this.form.controls.sourceId.value); }
  get destination() { return this.available().find(account => account.id === this.form.controls.destinationId.value); }
  get foreignTransfer() { return this.kind === 'Transfer' && !!this.source && !!this.destination && this.source.currency !== this.destination.currency; }

  get destinations() {
    if (this.kind === 'BalanceAdjustment') return this.available();
    if (this.kind === 'BenefitCredit') return this.available().filter(account => account.restricted);
    return this.cashAccounts().filter(account => account.id !== this.source?.id);
  }

  get dateMinimum() {
    return [this.source?.openingDate, this.destination?.openingDate].filter(Boolean).sort().at(-1) ?? '';
  }

  save(element: HTMLFormElement) {
    if (this.busy() || !element.reportValidity()) return;
    let payload: object;
    try { payload = this.payload(); }
    catch (error) { this.formError.set(error instanceof Error ? error.message : 'Revise os valores informados.'); return; }

    const content = JSON.stringify(payload);
    if (this.attempt?.content !== content) this.attempt = { content, requestId: createRequestId() };
    this.formError.set('');
    this.busy.set(true);
    this.http.post<Movement>(`${endpoint}/movements`, { ...payload, requestId: this.attempt.requestId }, { timeout: 15_000 })
      .pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
        next: saved => {
          this.busy.set(false);
          this.close();
          this.notice.set(saved);
          this.month.set(saved.date.slice(0, 7));
          this.load();
        },
        error: error => { this.busy.set(false); this.formError.set(apiError(error)); },
      });
  }

  displayMoney(amount: string, currency: string) { return financeMoney(amount, currency, this.privacy.hidden()); }
  displayAccount(id: number) { return this.accountNames().get(id) ?? `Conta ${id}`; }

  private payload() {
    const value = this.form.getRawValue();
    if (this.needsSource && !this.source) throw new Error('Selecione a conta de origem.');
    if (this.needsDestination && !this.destinations.some(account => account.id === value.destinationId))
      throw new Error('Selecione uma conta de destino válida.');

    const adjustment = value.kind === 'BalanceAdjustment';
    return {
      kind: value.kind, date: value.date, description: value.description.trim(),
      sourceAccountId: this.needsSource ? value.sourceId : null,
      destinationAccountId: this.needsDestination ? value.destinationId : null,
      amount: adjustment ? null : financeAmount(value.amount, 'Valor'),
      receivedAmount: this.foreignTransfer ? financeAmount(value.receivedAmount, 'Valor recebido') : null,
      observedBalance: adjustment ? financeAmount(value.observedBalance, 'Saldo observado') : null,
    };
  }
}
