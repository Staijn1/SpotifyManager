import { createActionGroup, emptyProps, props } from '@ngrx/store';
import {
  ChangeProposal,
  ForkSummary,
  NotificationSubscription,
  RefreshForkResult,
  SaveNotificationSubscription,
} from '../../core/fork-api';

export const ForkActions = createActionGroup({
  source: 'Forks',
  events: {
    Load: emptyProps(),
    Loaded: props<{ items: ReadonlyArray<ForkSummary> }>(),
    Failed: props<{ message: string }>(),
    'Load changes': props<{ forkId: string }>(),
    'Changes loaded': props<{ forkId: string; items: ReadonlyArray<ChangeProposal> }>(),
    'Changes failed': props<{ message: string }>(),
    Refresh: props<{ forkId: string }>(),
    Refreshed: props<{ result: RefreshForkResult }>(),
    'Refresh failed': props<{ message: string }>(),
    'Load notification subscription': props<{ forkId: string }>(),
    'Notification subscription loaded': props<{ subscription: NotificationSubscription }>(),
    'Notification subscription failed': props<{ message: string }>(),
    'Save notification subscription': props<{
      forkId: string;
      subscription: SaveNotificationSubscription;
    }>(),
    'Notification subscription saved': props<{ subscription: NotificationSubscription }>(),
    'Save notification subscription failed': props<{ message: string }>(),
  },
});
