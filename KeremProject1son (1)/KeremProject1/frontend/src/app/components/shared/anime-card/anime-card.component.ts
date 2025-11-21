import { Component, Input, Output, EventEmitter } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RankedItem } from '../../../core/models/entities/ranked-item.model';

@Component({
  selector: 'app-anime-card',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './anime-card.component.html',
  styleUrl: './anime-card.component.scss'
})
export class AnimeCardComponent {
  @Input() anime!: RankedItem;
  @Input() showRank: boolean = false;
  @Input() editable: boolean = false;
  @Output() onClick = new EventEmitter<RankedItem>();
  @Output() onDelete = new EventEmitter<number>();

  handleClick() {
    this.onClick.emit(this.anime);
  }

  handleDelete(event: Event) {
    event.stopPropagation();
    this.onDelete.emit(this.anime.id);
  }
}

