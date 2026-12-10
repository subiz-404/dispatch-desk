import { Component, DestroyRef, inject, signal } from '@angular/core';
import { bootstrapApplication } from '@angular/platform-browser';
import { HttpClient, provideHttpClient } from '@angular/common/http';
import { DatePipe } from '@angular/common';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Subject, timer, merge, switchMap, catchError, EMPTY, finalize } from 'rxjs';
type Stage = 'Pending' | 'Assigned' | 'InTransit' | 'Delivered';
interface Driver {
  id: number;
  name: string;
  available: boolean;
  version: number;
}
interface Delivery {
  id: number;
  destination: string;
  promisedUtc: string;
  status: Stage;
  driverId: number | null;
  version: number;
  late: boolean;
  atRisk: boolean;
  driverUnavailable: boolean;
}
interface Desk {
  serverUtc: string;
  drivers: Driver[];
  deliveries: Delivery[];
}
interface History {
  id: number;
  previousDriverId: number | null;
  driverId: number;
  changedUtc: string;
}
@Component({
  selector: 'app-root',
  imports: [DatePipe],
  template: ` <header>
      <h1>Dispatch Desk</h1>
      <p>Delivery operations · automatic refresh every 10 seconds</p>
    </header>
    <main>
      <div class="toolbar">
        <span>Last successful sync: {{ desk()?.serverUtc | date: 'mediumTime' }}</span
        ><button (click)="refresh.next()">Refresh</button>
      </div>
      @if (syncError()) {
        <p role="alert" class="error">{{ syncError() }}</p>
      }
      @if (message()) {
        <p role="status">{{ message() }}</p>
      }
      @if (desk(); as data) {
        <div class="scroll">
          <table>
            <thead>
              <tr>
                <th>Delivery / destination</th>
                <th>Status</th>
                <th>Promised time (local)</th>
                <th>Driver</th>
                <th>Attention</th>
                <th>Actions</th>
              </tr>
            </thead>
            <tbody>
              @for (d of data.deliveries; track d.id) {
                <tr [class.late]="d.late">
                  <td>
                    <strong>#{{ d.id }}</strong
                    ><br />{{ d.destination }}
                  </td>
                  <td>{{ d.status === 'InTransit' ? 'In Transit' : d.status }}</td>
                  <td>{{ d.promisedUtc | date: 'medium' }}</td>
                  <td>{{ name(d.driverId) }}</td>
                  <td>
                    @if (d.late) {
                      <strong class="error">Late</strong>
                    } @else if (d.atRisk) {
                      <strong class="risk">At risk</strong>
                    } @else {
                      —
                    }
                    @if (d.driverUnavailable && d.status !== 'Delivered') {
                      <div>Driver unavailable</div>
                    }
                  </td>
                  <td>
                    @if (d.status === 'Pending' || d.status === 'Assigned') {
                      <select #choice [attr.aria-label]="'Driver for ' + d.id">
                        <option value="">Choose driver</option>
                        @for (driver of data.drivers; track driver.id) {
                          <option [value]="driver.id" [disabled]="!eligible(driver, d)">
                            {{ driver.name }}{{ eligible(driver, d) ? '' : ' (unavailable/busy)' }}
                          </option>
                        }</select
                      ><button [disabled]="busy()" (click)="assign(d, choice.value)">
                        {{ d.status === 'Pending' ? 'Assign' : 'Reassign' }}
                      </button>
                    }
                    @if (d.status === 'Assigned') {
                      <button
                        [disabled]="busy() || d.driverUnavailable"
                        (click)="status(d, 'InTransit')"
                      >
                        Start transit
                      </button>
                    }
                    @if (d.status === 'InTransit') {
                      <button [disabled]="busy()" (click)="status(d, 'Delivered')">
                        Mark delivered
                      </button>
                    }
                    <button (click)="history(d.id)">History</button>
                  </td>
                </tr>
              }
            </tbody>
          </table>
        </div>
        <h2>Driver availability</h2>
        <p>Toggle to simulate an operations update.</p>
        <div class="drivers">
          @for (driver of data.drivers; track driver.id) {
            <div>
              {{ driver.name }} · {{ driver.available ? 'Available' : 'Unavailable' }}
              <button [disabled]="busy()" (click)="availability(driver)">Toggle</button>
            </div>
          }
        </div>
      }
      @if (historyId() !== null) {
        <section>
          <h2>Assignment history #{{ historyId() }}</h2>
          <button (click)="historyId.set(null)">Close</button>
          @if (historyError()) {
            <p role="alert">{{ historyError() }}</p>
          } @else if (historyLoading()) {
            <p>Loading…</p>
          } @else {
            @for (h of entries(); track h.id) {
              <p>
                {{ h.changedUtc | date: 'medium' }} · {{ name(h.previousDriverId) }} →
                {{ name(h.driverId) }}
              </p>
            } @empty {
              <p>No assignments yet.</p>
            }
          }
        </section>
      }
    </main>`
})
class App {
  private http = inject(HttpClient);
  private destroy = inject(DestroyRef);
  desk = signal<Desk | null>(null);
  syncError = signal('');
  message = signal('');
  busy = signal(false);
  refresh = new Subject<void>();
  historyId = signal<number | null>(null);
  entries = signal<History[]>([]);
  historyError = signal('');
  historyLoading = signal(false);
  private historyRequests = new Subject<number>();
  constructor() {
    merge(timer(0, 10000), this.refresh)
      .pipe(
        switchMap(() =>
          this.http.get<Desk>('/api/desk').pipe(
            catchError(() => {
              this.syncError.set(
                'Refresh failed. Showing last known data; retrying automatically.'
              );
              return EMPTY;
            })
          )
        ),
        takeUntilDestroyed(this.destroy)
      )
      .subscribe((data) => {
        this.desk.set(data);
        this.syncError.set('');
      });
    this.historyRequests
      .pipe(
        switchMap((id) =>
          this.http.get<History[]>(`/api/deliveries/${id}/history`).pipe(
            catchError(() => {
              this.historyError.set('Unable to load history.');
              this.historyLoading.set(false);
              return EMPTY;
            })
          )
        ),
        takeUntilDestroyed(this.destroy)
      )
      .subscribe((rows) => {
        this.entries.set(rows);
        this.historyLoading.set(false);
      });
  }
  name(id: number | null) {
    return this.desk()?.drivers.find((x) => x.id === id)?.name ?? '—';
  }
  eligible(driver: Driver, d: Delivery) {
    return (
      driver.available &&
      !this.desk()?.deliveries.some(
        (x) => x.id !== d.id && x.driverId === driver.id && x.status !== 'Delivered'
      )
    );
  }
  assign(d: Delivery, value: string) {
    if (!value) {
      this.message.set('Choose a driver first.');
      return;
    }
    this.write(`/api/deliveries/${d.id}/assignment`, {
      driverId: Number(value),
      version: d.version
    });
  }
  status(d: Delivery, status: Stage) {
    this.write(`/api/deliveries/${d.id}/status`, { status, version: d.version });
  }
  availability(d: Driver) {
    this.write(`/api/drivers/${d.id}/availability`, {
      available: !d.available,
      version: d.version
    });
  }
  history(id: number) {
    this.historyId.set(id);
    this.historyError.set('');
    this.historyLoading.set(true);
    this.historyRequests.next(id);
  }
  private write(url: string, body: object) {
    if (this.busy()) return;
    this.busy.set(true);
    this.message.set('');
    this.http
      .put(url, body)
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroy)
      )
      .subscribe({
        next: () => {
          this.message.set('Update saved.');
          this.refresh.next();
          const id = this.historyId();
          if (id !== null) this.history(id);
        },
        error: (e) => {
          this.message.set(e.error?.message ?? 'Update failed. Please retry.');
          this.refresh.next();
        }
      });
  }
}
bootstrapApplication(App, { providers: [provideHttpClient()] });
