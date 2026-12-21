import { Component, Input, ChangeDetectionStrategy } from '@angular/core';
import { LucideDynamicIcon } from '@lucide/angular';
import { ICONS } from '../icons/icons';

/** Single mapping from category key to Lucide icon. Decorative: the text label always sits next to it. */
@Component({
    selector: 'app-category-icon',
    imports: [LucideDynamicIcon],
    template: `
    @switch (category) {
      @case ('attraction') { <svg [lucideIcon]="icons.Landmark" [size]="size" [strokeWidth]="1.75"></svg> }
      @case ('restaurant') { <svg [lucideIcon]="icons.Utensils" [size]="size" [strokeWidth]="1.75"></svg> }
      @case ('accommodation') { <svg [lucideIcon]="icons.BedDouble" [size]="size" [strokeWidth]="1.75"></svg> }
      @case ('event') { <svg [lucideIcon]="icons.CalendarDays" [size]="size" [strokeWidth]="1.75"></svg> }
      @case ('nature') { <svg [lucideIcon]="icons.Trees" [size]="size" [strokeWidth]="1.75"></svg> }
      @default { <svg [lucideIcon]="icons.MapPin" [size]="size" [strokeWidth]="1.75"></svg> }
    }
  `,
    changeDetection: ChangeDetectionStrategy.Eager,
    styles: [':host { display: inline-flex; flex: none; } :host ::ng-deep svg { display: block; }']
})
export class CategoryIconComponent {
  readonly icons = ICONS;
  @Input() category = '';
  @Input() size = 16;
}
