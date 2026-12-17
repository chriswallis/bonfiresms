import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { Cadet } from '../../models/cadet.model';
import { CadetService } from '../../services/cadet.service';

@Component({
  selector: 'app-cadet-detail',
  imports: [RouterLink],
  templateUrl: './cadet-detail.component.html',
  styleUrl: './cadet-detail.component.css',
})
export class CadetDetailComponent implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly cadetService = inject(CadetService);

  protected readonly cadet = signal<Cadet | null>(null);
  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);
  protected readonly sortedQualifications = computed(() =>
    this.sortByDateDesc(this.cadet()?.qualifications ?? [], (q) => q.dateAwarded)
  );
  protected readonly sortedWeaponsHandlingTests = computed(() =>
    this.sortByDateDesc(this.cadet()?.weaponsHandlingTests ?? [], (w) => w.date)
  );

  ngOnInit(): void {
    const id = Number(this.route.snapshot.paramMap.get('id'));
    if (!id) {
      this.error.set('Invalid cadet ID.');
      this.loading.set(false);
      return;
    }

    this.loadCadet(id);
  }

  private loadCadet(id: number): void {
    this.loading.set(true);
    this.error.set(null);

    this.cadetService.getCadet(id).subscribe({
      next: (data) => {
        this.cadet.set(data);
        this.loading.set(false);
      },
      error: (err) => {
        this.error.set(err?.message || 'Failed to load cadet details.');
        this.loading.set(false);
      },
    });
  }

  deleteCadet(): void {
    const current = this.cadet();
    if (!current) return;

    if (!confirm(`Delete ${current.rank} ${current.firstname} ${current.surname}?`)) {
      return;
    }

    this.cadetService.deleteCadet(current.id).subscribe({
      next: () => this.router.navigate(['/cadets']),
      error: (err) => this.error.set(err?.message || 'Failed to delete cadet.'),
    });
  }

  isExpiryCurrent(expires: string | null): boolean {
    if (!expires) {
      return true;
    }

    const now = new Date();
    const today = `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-${String(now.getDate()).padStart(2, '0')}`;
    return expires >= today;
  }

  private sortByDateDesc<T>(items: T[], getDate: (item: T) => string | null): T[] {
    return [...items].sort((a, b) => (getDate(b) ?? '').localeCompare(getDate(a) ?? ''));
  }
}
