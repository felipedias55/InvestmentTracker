import { HttpClient } from '@angular/common/http';
import { NgTemplateOutlet } from '@angular/common';
import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormArray, FormControl, FormGroup, NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { formatBrazilianNumber } from '../../core/brazilian-number';
import { financeAmount, financeDate, financeMoney, financeToday } from './finance-format';
import { apiError } from '../../core/services/api-error';
import { ValuePrivacy } from '../../core/value-privacy';
import { EditPanel } from '../../shared/edit-panel';
import { UnsavedForm } from '../../shared/unsaved-changes';
import { AppIcon } from '../../shared/app-icon';
import { ListPaginator } from '../../shared/list-paginator';
import { rememberContext } from '../../shared/page-context';
import { financeCatalogOptions } from './finance-catalog-options';
import { cardImageUrl, FinanceImage, FinanceImageChange } from './finance-image';
import { FinanceImagePicker } from './finance-image-picker';

type CatalogKind = 'accounts' | 'cards' | 'categories';
type AccountKind = 'Bank' | 'Wallet' | 'Prepaid' | 'Benefit';
type CardKind = 'Credit' | 'Debit' | 'Prepaid' | 'Benefit';
interface Entry { id: number; name: string; archived: boolean }
interface Account extends Entry { kind: AccountKind; currency: string; openingBalance: string; openingDate: string; restricted: boolean; openingLocked: boolean }
interface Benefit { id: number; accountId: number; acceptance: string | null }
interface Card extends Entry {
  kind: CardKind; currency: string; issuer: string | null; network: string | null; accountId: number | null;
  closingDay: number | null; dueDay: number | null; creditLimit: string | null; benefits: Benefit[]; imageVersion?: string | null;
}
interface Catalog { accounts: Account[]; cards: Card[]; categories: Entry[] }
type BenefitForm = FormGroup<{
  id: FormControl<number | null>; purpose: FormControl<string>; acceptance: FormControl<string>;
  openingBalance: FormControl<string>; openingDate: FormControl<string>; archived: FormControl<boolean>;
}>;

const api = '/api/personal-finance';

@Component({
  selector: 'app-finance-catalogs-page',
  imports: [ReactiveFormsModule, RouterLink, MatButtonModule, MatFormFieldModule, MatInputModule, MatCheckboxModule,
    EditPanel, UnsavedForm, AppIcon, ListPaginator, NgTemplateOutlet, FinanceImage, FinanceImagePicker],
  templateUrl: './finance-catalogs-page.html',
  styleUrls: ['../../shared/registration-list.css', './finance-catalogs-page.css'],
})
export class FinanceCatalogsPage {
  private readonly http = inject(HttpClient);
  private readonly destroyRef = inject(DestroyRef);
  private readonly fb = inject(NonNullableFormBuilder);
  readonly privacy = inject(ValuePrivacy);
  readonly key = inject(ActivatedRoute).snapshot.data['financeCatalog'] as CatalogKind;
  readonly section = financeCatalogOptions.find(item => item.key === this.key)!;
  readonly accountLabels: Record<AccountKind, string> = { Bank: 'Conta bancária', Wallet: 'Carteira', Prepaid: 'Pré-pago', Benefit: 'Benefício' };
  readonly cardLabels: Record<CardKind, string> = { Credit: 'Crédito', Debit: 'Débito', Prepaid: 'Pré-pago', Benefit: 'Benefício' };
  readonly catalog = signal<Catalog>({ accounts: [], cards: [], categories: [] });
  readonly loading = signal(false);
  readonly loadError = signal('');
  readonly operationError = signal('');
  readonly formError = signal('');
  readonly message = signal('');
  readonly busy = signal(false);
  readonly imageBusy = signal(false);
  readonly showArchived = signal(false);
  readonly query = signal('');
  readonly pageIndex = signal(0);
  readonly pageSize = signal(10);
  readonly pendingArchive = signal<Entry | null>(null);
  readonly editor = signal<{ tab: CatalogKind; id: number | null } | null>(null);
  readonly editingCard = computed(() => this.catalog().cards.find(row => row.id === this.editor()?.id));
  readonly cardImage = cardImageUrl;
  readonly openingLocked = signal(false);
  readonly lockedBenefits = signal(new Set<number>());
  readonly form = this.fb.group({
    name: '', accountKind: this.fb.control<AccountKind>('Bank'), cardKind: this.fb.control<CardKind>('Credit'),
    currency: 'BRL', issuer: '', network: '', accountId: new FormControl<number | null>(null),
    closingDay: new FormControl<number | null>(null), dueDay: new FormControl<number | null>(null), creditLimit: '',
    openingBalance: '0,00', openingDate: financeToday(), benefits: new FormArray<BenefitForm>([]),
    imageChange: new FormControl<FinanceImageChange | null>(null),
  });
  readonly openingDateLimit = financeToday();
  readonly accountsById = computed(() => new Map(this.catalog().accounts.map(account => [account.id, account])));
  readonly paymentAccounts = computed(() => this.catalog().accounts.filter(account => !account.archived && !account.restricted));
  readonly listedAccounts = computed(() => this.visible(this.catalog().accounts));
  readonly listedCards = computed(() => this.visible(this.catalog().cards));
  readonly listedCategories = computed(() => this.visible(this.catalog().categories));
  readonly filteredCount = computed(() => this.key === 'accounts' ? this.listedAccounts().length
    : this.key === 'cards' ? this.listedCards().length : this.listedCategories().length);
  readonly totalCount = computed(() => this.catalog()[this.key].length);
  readonly currentPage = computed(() => Math.min(this.pageIndex(), Math.max(0, Math.ceil(this.filteredCount() / this.pageSize()) - 1)));
  readonly benefitForms = this.form.controls.benefits;

  private readonly context = rememberContext('finance-catalogs',
    () => ({ query: this.query(), showArchived: this.showArchived(), index: this.pageIndex(), size: this.pageSize() }),
    state => { this.query.set(state.query); this.showArchived.set(state.showArchived); this.pageIndex.set(state.index); this.pageSize.set(state.size); },
    () => !this.loading() && !this.loadError());

  constructor() { this.context.restore(this.key); this.load(); }

  load() {
    this.loading.set(true);
    this.loadError.set('');
    this.http.get<Catalog>(`${api}/catalogs`, { timeout: 8_000 }).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: result => { this.catalog.set(result); this.pageIndex.set(this.currentPage()); this.loading.set(false); },
      error: error => { this.loadError.set(apiError(error)); this.loading.set(false); },
    });
  }

  search(value: string) { this.query.set(value); this.pageIndex.set(0); }
  filterArchived(value: boolean) { this.showArchived.set(value); this.pageIndex.set(0); }
  changePage(event: { pageIndex: number; pageSize: number }) { this.pageIndex.set(event.pageIndex); this.pageSize.set(event.pageSize); }
  page<T extends Entry>(entries: T[]) {
    const start = this.currentPage() * this.pageSize();
    return entries.slice(start, start + this.pageSize());
  }

  open(entry?: Entry) {
    const tab = this.key;
    const card = tab === 'cards' ? entry as Card | undefined : undefined;
    const account = tab === 'accounts' ? entry as Account | undefined
      : card?.kind === 'Prepaid' ? this.account(card.accountId) : undefined;
    this.benefitForms.clear();
    for (const benefit of card?.benefits ?? []) this.benefitForms.push(this.benefitForm(benefit));
    this.openingLocked.set(account?.openingLocked ?? false);
    this.lockedBenefits.set(new Set((card?.benefits ?? []).filter(benefit => this.account(benefit.accountId)?.openingLocked).map(benefit => benefit.id)));
    this.form.reset({
      name: entry?.name ?? '', accountKind: account?.kind ?? 'Bank', cardKind: card?.kind ?? 'Credit',
      currency: card?.currency ?? account?.currency ?? 'BRL', issuer: card?.issuer ?? '', network: card?.network ?? '',
      accountId: card?.accountId ?? null, closingDay: card?.closingDay ?? null, dueDay: card?.dueDay ?? null,
      creditLimit: card?.creditLimit ? formatBrazilianNumber(card.creditLimit) : '',
      openingBalance: account ? formatBrazilianNumber(account.openingBalance) : '0,00', openingDate: account?.openingDate ?? financeToday(),
      benefits: this.benefitForms.getRawValue(),
    });
    this.formError.set('');
    this.imageBusy.set(false);
    this.editor.set({ tab, id: entry?.id ?? null });
  }

  close() { this.editor.set(null); }

  changeImage(change: FinanceImageChange | null) {
    this.form.controls.imageChange.markAsDirty();
    this.form.controls.imageChange.setValue(change);
  }

  onCardKindChanged() {
    this.form.controls.accountId.setValue(null);
    if (this.form.controls.cardKind.value === 'Benefit' && !this.benefitForms.length) this.addBenefit();
  }

  addBenefit() {
    this.benefitForms.push(this.benefitForm());
    this.form.markAsDirty();
  }

  removeBenefit(index: number) {
    const benefit = this.benefitForms.at(index);
    if (benefit.controls.id.value === null) this.benefitForms.removeAt(index);
    else benefit.controls.archived.setValue(true);
    this.form.markAsDirty();
  }

  save(element: HTMLFormElement) {
    const editor = this.editor();
    if (!editor || this.busy() || this.imageBusy()) return;
    if (!element.reportValidity()) return;
    let payload: object;
    try { payload = this.payload(editor.tab); }
    catch (error) { this.formError.set(error instanceof Error ? error.message : 'Revise os valores informados.'); return; }

    this.formError.set('');
    this.busy.set(true);
    const path = `${api}/${editor.tab}`;
    const request = editor.id === null ? this.http.post(path, payload) : this.http.put(`${path}/${editor.id}`, payload);
    request.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => { this.busy.set(false); this.close(); this.message.set('Cadastro salvo.'); this.load(); },
      error: error => { this.busy.set(false); this.formError.set(apiError(error)); },
    });
  }

  askArchive(entry: Entry) {
    this.operationError.set('');
    this.message.set('');
    this.pendingArchive.set(entry);
  }

  archive() {
    const entry = this.pendingArchive();
    if (!entry || this.busy()) return;
    this.operationError.set('');
    this.busy.set(true);
    this.http.post(`${api}/${this.key}/${entry.id}/archive`, null).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => { this.busy.set(false); this.pendingArchive.set(null); this.message.set('Cadastro arquivado.'); this.load(); },
      error: error => { this.busy.set(false); this.operationError.set(apiError(error)); },
    });
  }

  account(id: number | null) { return id === null ? undefined : this.accountsById().get(id); }
  displayMoney(amount: string, currency: string) { return financeMoney(amount, currency, this.privacy.hidden()); }
  readonly displayDate = financeDate;
  isStandalone(account: Account) { return account.kind === 'Bank' || account.kind === 'Wallet'; }

  private visible<T extends Entry>(entries: T[]) {
    const normalize = (value: string) => value.normalize('NFD').replace(/\p{M}/gu, '').toLocaleLowerCase('pt-BR');
    const query = normalize(this.query().trim());
    return entries.filter(entry => (this.showArchived() || !entry.archived) && normalize(entry.name).includes(query))
      .sort((a, b) => a.name.localeCompare(b.name, 'pt-BR') || a.id - b.id);
  }

  private benefitForm(benefit?: Benefit): BenefitForm {
    const account = benefit ? this.account(benefit.accountId) : undefined;
    return this.fb.group({
      id: new FormControl<number | null>(benefit?.id ?? null), purpose: account?.name ?? '',
      acceptance: benefit?.acceptance ?? '', openingBalance: account ? formatBrazilianNumber(account.openingBalance) : '0,00',
      openingDate: account?.openingDate ?? financeToday(), archived: account?.archived ?? false,
    });
  }

  private payload(tab: CatalogKind) {
    const value = this.form.getRawValue();
    if (tab === 'categories') return { name: value.name };
    const opening = () => ({ openingBalance: financeAmount(value.openingBalance, 'Saldo inicial'), openingDate: value.openingDate });
    if (tab === 'accounts') return { name: value.name, kind: value.accountKind, currency: value.currency, ...opening() };

    const card = { name: value.name, kind: value.cardKind, currency: value.currency, issuer: value.issuer, network: value.network,
      ...(value.imageChange ? { imageChange: value.imageChange } : {}) };
    switch (value.cardKind) {
      case 'Credit': return { ...card, accountId: value.accountId, closingDay: value.closingDay, dueDay: value.dueDay,
        creditLimit: value.creditLimit.trim() ? financeAmount(value.creditLimit, 'Limite') : null };
      case 'Debit': {
        const account = this.account(value.accountId);
        if (!account) throw new Error('Selecione a conta vinculada ao cartão de débito.');
        return { ...card, accountId: account.id, currency: account.currency };
      }
      case 'Prepaid': return { ...card, ...opening() };
      case 'Benefit': return { ...card, benefits: value.benefits.map(benefit => ({ ...benefit,
        openingBalance: benefit.archived ? null : financeAmount(benefit.openingBalance, 'Saldo inicial do benefício'),
      })) };
    }
  }

}
