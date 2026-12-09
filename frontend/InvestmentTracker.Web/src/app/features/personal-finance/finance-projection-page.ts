import { NgTemplateOutlet } from '@angular/common';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { apiError } from '../../core/services/api-error';
import { ValuePrivacy } from '../../core/value-privacy';
import { financeAmount, financeDate, financeMoney, financeMonth, financeToday } from './finance-format';

type Mode = 'account' | 'statement';
interface Option { id: number; name: string; currency: string; archived: boolean }
interface Link { page: 'expenses' | 'statements'; month: string; expenseId?: string; position?: number; cardId?: number }
interface Item {
  id: string; name: string; due: string; accountId: number | null; currency: string; amount: string;
  accountAmount: string | null; estimated: boolean; issue: 'Unassigned' | 'UnavailableAccount' | 'MissingEquivalent' | null;
  link: Link | null;
}
interface Day { date: string; balance: string; items: Item[] }
interface Allocations { budget: string; reserves: string; safetyMargin: string; available: string; cardSpending: string }
interface Balances { currency: string; opening: string; closing: string; minimum: string; plan: Allocations | null }
interface Account extends Balances {
  id: number; name: string; incomplete: boolean;
  shortfall: { date: string; amount: string; items: Item[] } | null; days: Day[];
}
interface Report {
  today: string; end: string; focusAccountId: number | null; incomplete: boolean;
  reserveCardSpending?: boolean;
  options: { accounts: Option[]; cards: Option[] };
  statement: { cardId: number; cardName: string; cycle: string; due: string; accountId: number | null; suggested: boolean } | null;
  accounts: Account[]; totals: Balances[];
  issues: Item[]; next: Item | null;
  simulation: { accountId: number; date: string; currency: string; amount: string;
    status: 'InsufficientBalance' | 'Shortfall' | 'Incomplete' | 'PlanningShortfall' | 'BelowSafetyMargin' | 'Covered' } | null;
}

@Component({
  selector: 'app-finance-projection-page',
  imports: [RouterLink, MatButtonModule, NgTemplateOutlet],
  templateUrl: './finance-projection-page.html',
  styleUrls: ['./finance-cash-page.css', './finance-projection-page.css'],
})
export class FinanceProjectionPage {
  private readonly http = inject(HttpClient);
  private readonly destroy = inject(DestroyRef);
  private readonly query = inject(ActivatedRoute).snapshot.queryParamMap;
  readonly privacy = inject(ValuePrivacy);
  readonly today = signal(financeToday());
  readonly mode = signal<Mode>(this.query.has('cardId') ? 'statement' : 'account');
  readonly accountId = signal(this.query.get('accountId') ?? '');
  readonly cardId = signal(this.query.get('cardId') ?? '');
  readonly cycle = signal(this.query.get('cycle') ?? '');
  readonly end = signal('');
  readonly date = signal('');
  readonly amount = signal('');
  readonly reserveCardSpending = signal(this.query.get('reserveCardSpending') === 'true');
  readonly report = signal<Report | null>(null);
  readonly error = signal('');
  readonly loading = signal(false);
  readonly dirty = signal(false);
  readonly accountNames = computed(() => new Map(this.report()?.options.accounts.map(row => [row.id, row.name])));
  readonly source = computed(() => {
    const data = this.report();
    const statement = data?.statement;
    const id = this.mode() === 'account' ? Number(this.accountId()) : statement?.cardId === Number(this.cardId()) &&
      (!this.cycle() || this.cycle() === statement.cycle) ? statement.accountId : null;
    return data?.options.accounts.find(row => row.id === id);
  });
  readonly issueLabels = {
    Unassigned: 'Origem a definir', UnavailableAccount: 'Conta de pagamento indisponível',
    MissingEquivalent: 'Valor na moeda da conta a definir',
  };
  readonly statusLabels = {
    InsufficientBalance: 'Saldo insuficiente na conta de origem na data da saída.',
    Shortfall: 'A conta de origem fica com saldo negativo no horizonte.',
    Incomplete: 'Faltam informações para verificar a cobertura da saída.',
    PlanningShortfall: 'A saída compromete valores já separados para o planejamento da conta.',
    BelowSafetyMargin: 'A saída compromete a margem de segurança da conta de origem.',
    Covered: 'A conta de origem cobre a saída e as alocações do período.',
  };

  constructor() { this.load(); }

  changeMode(value: string) {
    this.mode.set(value === 'statement' ? 'statement' : 'account');
    if (this.mode() === 'statement' && !this.cardId()) {
      const cards = this.report()?.options.cards ?? [];
      this.cardId.set(String(cards.find(row => !row.archived)?.id ?? cards[0]?.id ?? ''));
    }
    this.resetScenario();
  }

  resetScenario() {
    this.amount.set('');
    this.date.set(this.today());
    this.dirty.set(true);
  }

  load() {
    if (this.loading()) return;
    this.error.set('');
    const reserveCards = this.mode() === 'account' && this.reserveCardSpending();
    let params = new HttpParams();
    if (this.mode() === 'statement') {
      if (!this.cardId()) { this.error.set('Selecione um cartão de crédito.'); return; }
      params = params.set('cardId', this.cardId());
      if (this.cycle()) params = params.set('cycle', this.cycle());
    } else {
      if (this.accountId()) params = params.set('accountId', this.accountId());
      if (this.end()) params = params.set('end', this.end());
      if (reserveCards) params = params.set('reserveCardSpending', true);
    }
    if (this.amount().trim()) {
      try { params = params.set('amount', financeAmount(this.amount(), 'Valor da saída')); }
      catch (error) { this.error.set(error instanceof Error ? error.message : 'Informe um valor válido.'); return; }
      if (this.date()) params = params.set('date', this.date());
    }
    this.loading.set(true);
    this.http.get<Report>('/api/personal-finance/projection', { params, timeout: 20_000 }).pipe(takeUntilDestroyed(this.destroy)).subscribe({
      next: report => {
        this.loading.set(false);
        if (reserveCards && !report.reserveCardSpending) {
          this.error.set('Reinicie a API para carregar o cálculo com as compras do cartão.');
          return;
        }
        this.report.set(report);
        this.today.set(report.today);
        if (this.mode() === 'account' && !this.end()) this.end.set(report.end);
        if (!this.date()) this.date.set(report.today);
        this.dirty.set(false);
      },
      error: error => { this.error.set(apiError(error)); this.loading.set(false); },
    });
  }

  money(amount: string, currency: string) { return financeMoney(amount, currency, this.privacy.hidden()); }
  issueLabel(issue: NonNullable<Item['issue']>) { return this.issueLabels[issue]; }
  displayDate = financeDate;
  displayMonth = financeMonth;
  linkParams(link: Link) {
    return link.page === 'statements' ? { cycle: link.month, cardId: link.cardId }
      : { month: link.month, expenseId: link.expenseId, position: link.position };
  }
}
