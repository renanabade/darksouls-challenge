import { Component } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';

@Component({
  selector: 'app-root',
  imports: [RouterLink, RouterLinkActive, RouterOutlet],
  template: `
    <header class="top">
      <a class="brand" routerLink="/">Dark Souls Challenge</a>
      <nav class="nav" aria-label="Main">
        <a routerLink="/" routerLinkActive="active" [routerLinkActiveOptions]="here">Challenge</a>
        <a routerLink="/ranking" routerLinkActive="active">Ranking</a>
        <a routerLink="/account" routerLinkActive="active">Account</a>
      </nav>
    </header>
    <main class="page">
      <router-outlet />
    </main>
    <footer class="footer">
      A fan project, not affiliated with FromSoftware or Bandai Namco. It uses none of the game's art.
      <a href="https://github.com/renanabade/darksouls-challenge">Source on GitHub</a>
    </footer>
  `,
})
export class App {
  /** The first page, whatever challenge its address names. */
  protected readonly here = { paths: 'exact', queryParams: 'ignored', matrixParams: 'ignored', fragment: 'ignored' } as const;
}
