import { createReducer, on } from '@ngrx/store';
import {
  ChangeProposal,
  ForkSummary,
  NotificationSubscription,
  RefreshForkResult,
} from '../../core/fork-api';
import { ForkActions } from './forks.actions';

export interface ForksState {
  readonly items: ReadonlyArray<ForkSummary>;
  readonly loading: boolean;
  readonly error: string | null;
  readonly selectedForkId: string | null;
  readonly changes: ReadonlyArray<ChangeProposal>;
  readonly changesLoading: boolean;
  readonly refreshing: boolean;
  readonly refreshResult: RefreshForkResult | null;
  readonly changesError: string | null;
  readonly notificationSubscription: NotificationSubscription | null;
  readonly notificationLoading: boolean;
  readonly notificationSaving: boolean;
  readonly notificationError: string | null;
}

const initialState: ForksState = {
  items: [],
  loading: false,
  error: null,
  selectedForkId: null,
  changes: [],
  changesLoading: false,
  refreshing: false,
  refreshResult: null,
  changesError: null,
  notificationSubscription: null,
  notificationLoading: false,
  notificationSaving: false,
  notificationError: null,
};

export const forksReducer = createReducer(
  initialState,
  on(ForkActions.load, (state) => ({ ...state, loading: true, error: null })),
  on(ForkActions.loaded, (state, action) => ({
    ...state,
    items: action.items,
    loading: false,
    error: null,
  })),
  on(ForkActions.failed, (state, action) => ({
    ...state,
    loading: false,
    error: action.message,
  })),
  on(ForkActions.loadChanges, (state, action) => ({
    ...state,
    selectedForkId: action.forkId,
    changes: [],
    changesLoading: true,
    changesError: null,
  })),
  on(ForkActions.changesLoaded, (state, action) => ({
    ...state,
    selectedForkId: action.forkId,
    changes: action.items,
    changesLoading: false,
    changesError: null,
  })),
  on(ForkActions.changesFailed, (state, action) => ({
    ...state,
    changesLoading: false,
    changesError: action.message,
  })),
  on(ForkActions.refresh, (state) => ({
    ...state,
    refreshing: true,
    refreshResult: null,
    changesError: null,
  })),
  on(ForkActions.refreshed, (state, action) => ({
    ...state,
    refreshing: false,
    refreshResult: action.result,
  })),
  on(ForkActions.refreshFailed, (state, action) => ({
    ...state,
    refreshing: false,
    changesError: action.message,
  })),
  on(ForkActions.loadNotificationSubscription, (state) => ({
    ...state,
    notificationLoading: true,
    notificationError: null,
  })),
  on(ForkActions.notificationSubscriptionLoaded, (state, action) => ({
    ...state,
    notificationSubscription: action.subscription,
    notificationLoading: false,
    notificationError: null,
  })),
  on(ForkActions.notificationSubscriptionFailed, (state, action) => ({
    ...state,
    notificationLoading: false,
    notificationError: action.message,
  })),
  on(ForkActions.saveNotificationSubscription, (state) => ({
    ...state,
    notificationSaving: true,
    notificationError: null,
  })),
  on(ForkActions.notificationSubscriptionSaved, (state, action) => ({
    ...state,
    notificationSubscription: action.subscription,
    notificationSaving: false,
    notificationError: null,
  })),
  on(ForkActions.saveNotificationSubscriptionFailed, (state, action) => ({
    ...state,
    notificationSaving: false,
    notificationError: action.message,
  })),
);
