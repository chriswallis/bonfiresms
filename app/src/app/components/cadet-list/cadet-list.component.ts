import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { Cadet } from '../../models/cadet.model';
import { CadetService } from '../../services/cadet.service';

@Component({
  selector: 'app-cadet-list',
  imports: [FormsModule],
  templateUrl: './cadet-list.component.html',
  styleUrl: './cadet-list.component.css',
})
export class CadetListComponent implements OnInit {
  private readonly cadetService = inject(CadetService);
  private readonly router = inject(Router);

  protected readonly cadets = signal<Cadet[]>([]);
  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);
  protected readonly search = signal('');

  ngOnInit(): void {
    this.loadCadets();
  }

  loadCadets(): void {
    this.loading.set(true);
    this.error.set(null);

    this.cadetService.getCadets(this.search()).subscribe({
      next: (data) => {
        this.cadets.set(data);
        this.loading.set(false);
      },
      error: (err) => {
        this.error.set(err?.message || 'Failed to load cadets from the API.');
        this.loading.set(false);
      },
    });
  }

  onSearchChange(value: string): void {
    this.search.set(value);
    this.loadCadets();
  }

  viewCadet(id: number): void {
    this.router.navigate(['/cadets', id]);
  }

  deleteCadet(event: Event, cadet: Cadet): void {
    event.stopPropagation();
    if (!confirm(`Delete ${cadet.rank} ${cadet.firstname} ${cadet.surname}?`)) {
      return;
    }

    this.cadetService.deleteCadet(cadet.id).subscribe({
      next: () => this.loadCadets(),
      error: (err) => this.error.set(err?.message || 'Failed to delete cadet.'),
    });
  }
}
