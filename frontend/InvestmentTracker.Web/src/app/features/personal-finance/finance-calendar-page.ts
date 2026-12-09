import { NgTemplateOutlet } from '@angular/common';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { RouterLink } from '@angular/router';
import { Subject, catchError, map, of, switchMap } from 'rxjs';
import { apiError } from '../../core/services/api-error';
import { ValuePrivacy } from '../../core/value-privacy';
import { financeDate, financeMoney, financeMonth, financeToday } from './finance-format';

const views = {
  Agenda: { title: 'Agenda', description: 'Vencimentos de despesas diretas e saldo a pagar de cada fatura.' },
  Competence: { title: 'Competência', description: 'Consumo pela competência, com estimativas separadas. Reembolsos e estornos usam a data em que ocorreram.' },
  Cash: { title: 'Caixa realizado', description: 'Entradas e saídas pela data efetiva, na moeda de cada conta.' },
} as const;
type View = keyof typeof views;

const labels: Record<string, string> = {
  DirectPending: 'Despesas a pagar', StatementPending: 'Faturas a pagar', Expense: 'Despesas',
  EstimatedExpense: 'Despesas estimadas', Refund: 'Reembolsos', ExpenseReversal: 'Estornos em conta',
  CardCredit: 'Estornos no cartão', StatementFee: 'Encargos de fatura', StatementCredit: 'Créditos de fatura',
  Income: 'Receitas', InvestmentWithdrawal: 'Resgates de investimentos',
  InvestmentAllocation: 'Destinações para investimentos', Transfer: 'Transferência',
  TransferIn: 'Transferências recebidas', TransferOut: 'Transferências enviadas',
  BalanceAdjustment: 'Ajustes de saldo', BenefitCredit: 'Créditos de benefícios',
  ExpensePayment: 'Pagamentos de despesas', StatementPayment: 'Pagamentos de faturas',
};

interface Option { id: number; name: string; currency: string | null; archived: boolean }
interface Total { kind: string; currency: string; amount: string }
interface CalendarAmount extends Total { accountId: number | null }
interface Period { date: string; count: number; totals: Total[] }
interface Category { id: number; name: string; count: number; totals: Total[] }
interface EntryLink { page: 'expenses' | 'statements' | 'cash'; month: string; expenseId?: string; position?: number; cardId?: number }
interface Entry {
  id: string; date: string; name: string; kind: string; categoryId: number | null; cardId: number | null;
  merchant: string | null; notes: string | null; forReview: boolean; overdue: boolean; amounts: CalendarAmount[];
  link: EntryLink; detail: string | null; equivalent: CalendarAmount | null;
}
interface CalendarReport {
  today: string; options: Record<'accounts' | 'cards' | 'categories', Option[]>;
  annual: Period; selected: Period; months: Period[]; days: Period[]; categories: Category[];
  earlierOverdue: Entry[]; earlierOverdueCount: number; page: number; pageSize: number; total: number; entries: Entry[];
}

const monthName = new Intl.DateTimeFormat('pt-BR', { month: 'long', timeZone: 'UTC' });
const longDate = new Intl.DateTimeFormat('pt-BR', { dateStyle: 'full', timeZone: 'UTC' });
const midnight = (iso: string) => new Date(iso + 'T00:00:00Z');

@Component({
  selector: 'app-finance-calendar-page',
  imports: [MatButtonModule, NgTemplateOutlet, RouterLink],
  templateUrl: './finance-calendar-page.html',
  styleUrl: './finance-calendar-page.css',
})
export class FinanceCalendarPage {
  private readonly http = inject(HttpClient);
  private readonly destroy = inject(DestroyRef);
  private readonly privacy = inject(ValuePrivacy);
  private readonly requests = new Subject<HttpParams>();
  private searchTimer?: ReturnType<typeof setTimeout>;
  private readonly current = financeToday();
  readonly views = views;
  readonly viewKeys = Object.keys(views) as View[];
  readonly view = signal<View>('Agenda');
  readonly period = signal(this.current.slice(0, 7));
  readonly annualMode = signal(false);
  readonly day = signal<string | null>(null);
  readonly account = signal('');
  readonly card = signal('');
  readonly category = signal('');
  readonly search = signal('');
  readonly forReview = signal(false);
  readonly report = signal<CalendarReport | null>(null);
  readonly loading = signal(false);
  readonly error = signal('');
  readonly weekdays = ['Dom', 'Seg', 'Ter', 'Qua', 'Qui', 'Sex', 'Sáb'];
  readonly year = computed(() => Number(this.period().slice(0, 4)));
  readonly displayedMonth = computed(() => financeMonth(this.period()));
  readonly activeMonth = computed(() => this.report()?.months.find(row => row.date.startsWith(this.period())));
  readonly blanks = computed(() => Array.from({ length: midnight(this.period() + '-01').getUTCDay() }));
  readonly accountNames = computed(() => new Map(this.report()?.options.accounts.map(row => [row.id, row.name])));
  readonly categoryNames = computed(() => new Map(this.report()?.options.categories.map(row => [row.id, row.name])));
  readonly pageCount = computed(() => {
    const data = this.report();
    return data ? Math.max(1, Math.ceil(data.total / data.pageSize)) : 1;
  });
  readonly hasFilters = computed(() => !!(this.account() || this.card() || this.category() || this.search() || this.forReview()));

  constructor() {
    this.requests.pipe(
      switchMap(params => this.http.get<CalendarReport>('/api/personal-finance/calendar', { params, timeout: 15_000 }).pipe(
        map(report => ({ report, error: '' })),
        catchError(error => of({ report: null, error: apiError(error) })),
      )),
      takeUntilDestroyed(this.destroy),
    ).subscribe(({ report, error }) => {
      if (report) this.report.set(report);
      this.error.set(error);
      this.loading.set(false);
    });
    this.destroy.onDestroy(() => clearTimeout(this.searchTimer));
    this.load();
  }

  load(page = 1) {
    clearTimeout(this.searchTimer);
    let params = new HttpParams().set('view', this.view()).set('year', this.year()).set('page', page);
    if (!this.annualMode()) params = params.set('month', Number(this.period().slice(5)));
    const day = this.day();
    if (day && !this.annualMode()) params = params.set('day', Number(day.slice(8)));
    if (this.account()) params = params.set('accountId', this.account());
    if (this.card()) params = params.set('cardId', this.card());
    if (this.category()) params = params.set('categoryId', this.category());
    if (this.search().trim()) params = params.set('search', this.search().trim());
    if (this.forReview()) params = params.set('forReview', true);
    this.loading.set(true);
    this.error.set('');
    this.requests.next(params);
  }

  selectView(view: View) { this.view.set(view); this.load(); }
  selectScale(annual: boolean) { this.annualMode.set(annual); this.day.set(null); this.load(); }

  selectPeriod(month: string) {
    if (!/^\d{4}-(?:0[1-9]|1[0-2])$/.test(month) || month.startsWith('0000')) return;
    this.period.set(month);
    this.day.set(null);
    this.load();
  }

  selectYear(value: string) {
    const year = Number(value);
    if (!Number.isInteger(year) || year < 1 || year > 9999) return;
    this.selectPeriod(String(year).padStart(4, '0') + this.period().slice(4));
  }

  shiftPeriod(offset: number) {
    if (this.annualMode()) { this.selectYear(String(this.year() + offset)); return; }
    const date = midnight(this.period() + '-01');
    date.setUTCMonth(date.getUTCMonth() + offset);
    if (date.getUTCFullYear() >= 1 && date.getUTCFullYear() <= 9999) this.selectPeriod(date.toISOString().slice(0, 7));
  }

  openMonth(date: string) {
    this.annualMode.set(false);
    this.selectPeriod(date.slice(0, 7));
  }

  selectDay(date: string | null) { this.day.set(date === this.day() ? null : date); this.load(); }
  selectCategory(id: number) { this.category.set(String(id)); this.load(); }

  updateSearch(value: string) {
    this.search.set(value);
    clearTimeout(this.searchTimer);
    this.searchTimer = setTimeout(() => this.load(), 300);
  }

  clearFilters() {
    this.account.set(''); this.card.set(''); this.category.set(''); this.search.set(''); this.forReview.set(false);
    this.load();
  }

  displayMoney(total: Total) { return financeMoney(total.amount, total.currency, this.privacy.hidden()); }
  displayKind(kind: string) { return labels[kind] ?? kind; }
  displayDate = financeDate;
  displayMonth = (date: string) => monthName.format(midnight(date));
  displayDay = (date: string) => longDate.format(midnight(date));

  linkParams(link: EntryLink) {
    return link.page === 'statements' ? { cycle: link.month, cardId: link.cardId }
      : { month: link.month, expenseId: link.expenseId, position: link.position };
  }
}
