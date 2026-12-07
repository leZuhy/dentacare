import { Component, Input } from '@angular/core';
import { DENTIST_RATING_CONSTRAINTS } from '../../dentist-rating-constraints';

/**
 * Shows a rating as stars (display only, no clicking).
 *
 *   <app-rating-stars [score]="4" />      -> ★★★★☆
 *   <app-rating-stars [score]="4.3" />    -> ★★★★☆ (rounded to a whole star)
 *
 * The exact value (e.g. 4,3) is shown next to the stars by the page itself;
 * a screen reader gets it from aria-label ("Ocjena 4,3 od 5").
 */
@Component({
  selector: 'app-rating-stars',
  standalone: false,
  templateUrl: './rating-stars.component.html',
  styleUrl: './rating-stars.component.scss'
})
export class RatingStarsComponent {
  /** 1–5, or an average with decimals */
  @Input({ required: true }) score!: number;

  readonly max = DENTIST_RATING_CONSTRAINTS.scoreMax;

  /** [1, 2, 3, 4, 5]: one item per star (C#: Enumerable.Range(1, 5)) */
  readonly positions = Array.from({ length: this.max }, (_, i) => i + 1);

  /** number of full stars: the score rounded to the nearest whole number */
  get fullStars(): number {
    return Math.round(this.score);
  }
}
