import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';

export interface ForkSummary {
  readonly id: string;
  readonly sourcePlaylistId: string;
  readonly externalPlaylistId: string | null;
  readonly provider: 'Spotify';
  readonly sourceName: string;
  readonly name: string;
  readonly status: 'pending' | 'active' | 'failed' | 'disconnected';
  readonly proposedChangeCount: number;
  readonly failureReason: string | null;
  readonly providerUrl: string | null;
  readonly createdAt: string;
  readonly updatedAt: string;
}

interface ForkListResponse {
  readonly items: ReadonlyArray<ForkSummary>;
}

export interface ChangeProposal {
  readonly id: string;
  readonly type: 'added' | 'removed' | 'reordered' | 'unavailable' | 'local' | 'skipped';
  readonly occurrenceKey: string;
  readonly title: string;
  readonly artists: ReadonlyArray<string>;
  readonly availability: string;
  readonly fromPosition: number | null;
  readonly toPosition: number | null;
  readonly reviewStatus: string;
  readonly createdAt: string;
}

interface ChangeListResponse {
  readonly items: ReadonlyArray<ChangeProposal>;
}

export interface RefreshForkResult {
  readonly forkId: string;
  readonly sourceChanged: boolean;
  readonly proposedChangeCount: number;
  readonly checkedAt: string;
}

export type DigestIntervalKind = 'daily' | 'weekly' | 'monthly' | 'custom';

export interface NotificationSubscription {
  readonly id: string | null;
  readonly forkId: string;
  readonly enabled: boolean;
  readonly intervalKind: DigestIntervalKind;
  readonly customIntervalDays: number | null;
  readonly timeZone: string;
  readonly deliveryEmail: string;
  readonly nextDueAt: string | null;
  readonly lastEvaluatedAt: string | null;
  readonly lastSentAt: string | null;
}

export interface SaveNotificationSubscription {
  readonly enabled: boolean;
  readonly intervalKind: DigestIntervalKind;
  readonly customIntervalDays: number | null;
  readonly timeZone: string;
  readonly deliveryEmail: string;
}

@Injectable({ providedIn: 'root' })
export class ForkApi {
  private readonly http = inject(HttpClient);

  load() {
    return this.http.get<ForkListResponse>('/api/v1/forks');
  }

  loadChanges(forkId: string) {
    return this.http.get<ChangeListResponse>(
      `/api/v1/forks/${encodeURIComponent(forkId)}/changes`,
    );
  }

  refresh(forkId: string) {
    return this.http.post<RefreshForkResult>(
      `/api/v1/forks/${encodeURIComponent(forkId)}/refresh`,
      {},
    );
  }

  loadNotificationSubscription(forkId: string) {
    return this.http.get<NotificationSubscription>(
      `/api/v1/forks/${encodeURIComponent(forkId)}/notification-subscription`,
    );
  }

  saveNotificationSubscription(forkId: string, subscription: SaveNotificationSubscription) {
    return this.http.put<NotificationSubscription>(
      `/api/v1/forks/${encodeURIComponent(forkId)}/notification-subscription`,
      subscription,
    );
  }
}
