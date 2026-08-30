import { Component } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { HlmCardImports } from '@spartan-ng/helm/card';
import { uiEnvironment } from './core/config/ui-environment';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, HlmButtonImports, HlmCardImports],
  templateUrl: './app.html',
  styleUrl: './app.css',
})
export class App {
  protected readonly environmentName = uiEnvironment.label;
}
