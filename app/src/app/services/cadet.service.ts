import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { Cadet } from '../models/cadet.model';

@Injectable({
  providedIn: 'root',
})
export class CadetService {
  private readonly http = inject(HttpClient);
  private readonly apiUrl = '/api/cadets';

  getCadets(search?: string): Observable<Cadet[]> {
    let params = new HttpParams();
    if (search && search.trim()) {
      params = params.set('search', search.trim());
    }
    return this.http.get<Cadet[]>(this.apiUrl, { params });
  }

  getCadet(id: number): Observable<Cadet> {
    return this.http.get<Cadet>(`${this.apiUrl}/${id}`);
  }

  deleteCadet(id: number): Observable<void> {
    return this.http.delete<void>(`${this.apiUrl}/${id}`);
  }
}
