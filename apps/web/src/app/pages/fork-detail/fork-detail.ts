import { DatePipe } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  input,
  signal,
} from '@angular/core';
import { RouterLink } from '@angular/router';
import { Store } from '@ngrx/store';
import {
  DigestIntervalKind,
  ForkSummary,
  SaveNotificationSubscription,
} from '../../core/fork-api';
import { AppState } from '../../state/app.state';
import { ForkActions } from '../../state/forks/forks.actions';

@Component({
  selector: 'app-fork-detail-page',
  imports: [DatePipe, RouterLink],
  templateUrl: './fork-detail.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ForkDetailPage {
  private readonly store = inject(Store<AppState>);
  private loadedKey = '';
  private loadedSubscriptionVersion = '';

  readonly forkId = input('');
  protected readonly providerState = this.store.selectSignal((state) => state.providerConnections);
  protected readonly forksState = this.store.selectSignal((state) => state.forks);
  protected readonly fork = computed(() =>
    this.forksState().items.find((item: ForkSummary) => item.id === this.forkId()),
  );
  protected readonly notificationForm = signal<SaveNotificationSubscription>({
    enabled: false,
    intervalKind: 'weekly',
    customIntervalDays: null,
    timeZone: Intl.DateTimeFormat().resolvedOptions().timeZone || 'UTC',
    deliveryEmail: '',
  });

  private readonly loadWhenConnected = effect(() => {
    const connection = this.providerState().connections[0];
    const forkId = this.forkId();
    const key = connection?.status === 'active' ? `${connection.id}:${forkId}` : '';
    if (forkId && key && key !== this.loadedKey) {
      this.loadedKey = key;
      this.store.dispatch(ForkActions.load());
      this.store.dispatch(ForkActions.loadChanges({ forkId }));
      this.store.dispatch(ForkActions.loadNotificationSubscription({ forkId }));
    }
  });

  private readonly syncNotificationForm = effect(() => {
    const subscription = this.forksState().notificationSubscription;
    if (!subscription || subscription.forkId !== this.forkId()) {
      return;
    }

    const version = `${subscription.id}:${subscription.nextDueAt}:${subscription.lastSentAt}`;
    if (version !== this.loadedSubscriptionVersion) {
      this.loadedSubscriptionVersion = version;
      this.notificationForm.set({
        enabled: subscription.enabled,
        intervalKind: subscription.intervalKind,
        customIntervalDays: subscription.customIntervalDays,
        timeZone: subscription.timeZone,
        deliveryEmail: subscription.deliveryEmail,
      });
    }
  });

  protected refresh(): void {
    const forkId = this.forkId();
    if (forkId && !this.forksState().refreshing) {
      this.store.dispatch(ForkActions.refresh({ forkId }));
    }
  }

  protected setDigestEnabled(event: Event): void {
    const enabled = (event.target as HTMLInputElement).checked;
    this.notificationForm.update((form) => ({ ...form, enabled }));
  }

  protected setDigestInterval(event: Event): void {
    const intervalKind = (event.target as HTMLSelectElement).value as DigestIntervalKind;
    this.notificationForm.update((form) => ({
      ...form,
      intervalKind,
      customIntervalDays: intervalKind === 'custom' ? (form.customIntervalDays ?? 14) : null,
    }));
  }

  protected setCustomIntervalDays(event: Event): void {
    const customIntervalDays = Number((event.target as HTMLInputElement).value);
    this.notificationForm.update((form) => ({ ...form, customIntervalDays }));
  }

  protected setDeliveryEmail(event: Event): void {
    const deliveryEmail = (event.target as HTMLInputElement).value;
    this.notificationForm.update((form) => ({ ...form, deliveryEmail }));
  }

  protected saveDigestSettings(): void {
    const forkId = this.forkId();
    if (forkId && !this.forksState().notificationSaving) {
      this.store.dispatch(
        ForkActions.saveNotificationSubscription({
          forkId,
          subscription: this.notificationForm(),
        }),
      );
    }
  }
}
