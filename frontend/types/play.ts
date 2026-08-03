export type FormationLabel = '2x2' | '3x1_trips' | 'bunch' | 'empty' | 'condensed' | 'unknown'

export interface MotionEvent {
  player_track_id?: number
  direction?: string
  start_seconds_before_snap?: number
  speed_yards_per_second?: number
  motion_type?: 'jet' | 'return' | 'orbit' | 'short' | 'unknown'
}

export interface AlertItem {
  type: string
  confidence: number
  requires_human_review: boolean
}

export interface PlayReport {
  play_id: string
  formation: {
    label: FormationLabel
    confidence: number
  }
  target_receiver: {
    track_id?: number
    alignment?: string
    on_line_estimate?: boolean
    motion?: string
  }
  motion_event: MotionEvent
  alerts: AlertItem[]
  report_path?: string
  annotated_video_path?: string
}
