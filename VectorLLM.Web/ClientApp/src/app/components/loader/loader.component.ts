import { Component, input } from '@angular/core';

@Component({
  selector: 'app-loader',
  template: `
    @if (variant() === 'bar') {
      <div class="loader-bar" role="progressbar" [attr.aria-label]="label()">
        <div class="loader-bar-inner"></div>
      </div>
    } @else if (variant() === 'inline') {
      <span class="action-group-inline" role="status">
        <span class="spinner" aria-hidden="true"></span>
        @if (label()) {
          <span>{{ label() }}</span>
        }
      </span>
    } @else {
      <div class="loader-box" role="status">
        <span class="spinner spinner-lg" aria-hidden="true"></span>
        <span>{{ label() }}</span>
      </div>
    }
  `
})
export class LoaderComponent {
  readonly label = input('Loading...');
  readonly variant = input<'block' | 'inline' | 'bar'>('block');
}
