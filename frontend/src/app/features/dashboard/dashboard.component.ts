import { Component } from '@angular/core';

@Component({
  selector: 'app-dashboard',
  template: `
    <section aria-labelledby="dashboard-title">
      <h1 id="dashboard-title" class="text-2xl font-semibold tracking-tight">Dashboard</h1>
      <p class="mt-2 text-muted-foreground">Your authenticated workspace is ready.</p>
    </section>
  `,
})
export class DashboardComponent {}
