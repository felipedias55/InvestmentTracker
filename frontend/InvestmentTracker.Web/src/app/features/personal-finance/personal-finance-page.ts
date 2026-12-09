import { HttpClient } from '@angular/common/http';
import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { RouterLink } from '@angular/router';
import { catchError, finalize, forkJoin, of, switchMap } from 'rxjs';
import { ValuePrivacy } from '../../core/value-privacy';
import { financeDate, financeMoney, financeMonth, financeToday } from './finance-format';
import { cardImageUrl, FinanceImage, statementImageUrl } from './finance-image';

const endpoint = '/api/personal-finance';
interface CashOverview {
  asOf: string;
  totals: { currency: string; freeBalance: string; income: string }[];
}
interface SpendingProjection {
  reserveCardSpending: boolean;
  totals: { currency: string; minimum: string; incomplete: boolean; plan: { available: string; cardSpending: string } | null }[];
}
interface UpcomingEntry {
  id: string; date: string; name: string; overdue: boolean;
  detail: string | null;
  imageVersion?: string | null; cardImageVersion?: string | null;
  amounts: { currency: string; amount: string }[];
  link: { page: 'expenses' | 'statements'; month: string; expenseId?: string; position?: number; cardId?: number };
}
interface Agenda {
  selected: { totals: { kind: string; currency: string; amount: string }[] };
  entries: UpcomingEntry[];
  earlierOverdueCount: number;
  page: number;
  pageSize: number;
  total: number;
}

@Component({
  selector: 'app-personal-finance-page',
  imports: [MatButtonModule, RouterLink, FinanceImage],
  templateUrl: './personal-finance-page.html',
  styleUrl: './personal-finance-page.css',
})
export class PersonalFinancePage {
  private readonly http = inject(HttpClient);
  private readonly destroyRef = inject(DestroyRef);
  private readonly privacy = inject(ValuePrivacy);
  readonly month = financeToday().slice(0, 7);
  readonly periodLabel = financeMonth(this.month);
  readonly dateLabel = financeDate;
  readonly cardImage = cardImageUrl;
  readonly statementImage = statementImageUrl;
  readonly status = signal<'loading' | 'ready' | 'unavailable'>('loading');
  readonly cash = signal<CashOverview | null>(null);
  readonly spending = signal<SpendingProjection | null>(null);
  readonly agenda = signal<Agenda | null>(null);
  readonly agendaLoading = signal(false);
  readonly agendaError = signal(false);
  readonly agendaPageCount = computed(() => {
    const agenda = this.agenda();
    return agenda ? Math.ceil(agenda.total / agenda.pageSize) : 0;
  });
  readonly summary = computed(() => {
    const cash = this.cash();
    const agenda = this.agenda();
    const spending = this.spending();
    const currencies = new Set([
      ...(cash?.totals.map(row => row.currency) ?? []),
      ...(agenda?.selected.totals.map(row => row.currency) ?? []),
      ...(spending?.totals.map(row => row.currency) ?? []),
    ]);
    return [...currencies].sort().map(currency => {
      const balance = cash?.totals.find(row => row.currency === currency);
      const projection = spending?.totals.find(row => row.currency === currency);
      const pending = (kind: string) => agenda?.selected.totals.find(row => row.currency === currency && row.kind === kind)?.amount ?? '0.00';
      return {
        currency, balance: cash ? balance?.freeBalance ?? '0.00' : null, income: cash ? balance?.income ?? '0.00' : null,
        expenses: agenda ? pending('DirectPending') : null, statements: agenda ? pending('StatementPending') : null,
        available: projection && !projection.incomplete ? projection.plan?.available ?? projection.minimum : null,
        cardSpending: projection?.plan?.cardSpending,
        incomplete: projection?.incomplete,
      };
    });
  });
  constructor() {
    this.checkStatus();
  }

  checkStatus() {
    if (this.agendaLoading()) return;
    this.agendaError.set(false);
    this.cash.set(null);
    this.spending.set(null);
    this.agenda.set(null);
    this.status.set('loading');
    const month = this.month;
    this.http.get<{ status: string }>(endpoint + '/status', { timeout: 8_000 })
      .pipe(
        switchMap(response => response.status === 'ok' ? forkJoin({
          cash: this.http.get<CashOverview>(endpoint + '/cash', { params: { month }, timeout: 10_000 }).pipe(catchError(() => of(null))),
          agenda: this.fetchAgenda(1).pipe(catchError(() => of(null))),
          spending: this.http.get<SpendingProjection>(endpoint + '/projection', { params: { reserveCardSpending: true }, timeout: 10_000 })
            .pipe(catchError(() => of(null))),
        }) : of(null)),
        catchError(() => of(null)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: result => {
          this.cash.set(result?.cash ?? null);
          this.agenda.set(result?.agenda ?? null);
          this.spending.set(result?.spending?.reserveCardSpending ? result.spending : null);
          this.status.set(result ? 'ready' : 'unavailable');
        },
      });
  }

  loadAgendaPage(page: number) {
    if (this.agendaLoading()) return;
    this.agendaLoading.set(true);
    this.agendaError.set(false);
    this.fetchAgenda(page)
      .pipe(takeUntilDestroyed(this.destroyRef), finalize(() => this.agendaLoading.set(false)))
      .subscribe({
        next: agenda => this.agenda.set(agenda),
        error: () => this.agendaError.set(true),
      });
  }

  private fetchAgenda(page: number) {
    return this.http.get<Agenda>(endpoint + '/calendar', { params: {
      view: 'Agenda', year: Number(this.month.slice(0, 4)), month: Number(this.month.slice(5)), page,
    }, timeout: 10_000 });
  }

  money(amount: string | null, currency: string) {
    return amount === null ? 'Indisponível' : financeMoney(amount, currency, this.privacy.hidden());
  }

  linkParams(link: UpcomingEntry['link']) {
    return link.page === 'statements' ? { cycle: link.month, cardId: link.cardId }
      : { month: link.month, expenseId: link.expenseId, position: link.position };
  }
}
