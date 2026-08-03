"use client"

import { useState } from 'react'
import type { PlayReport } from '@/types/play'

const API_BASE = process.env.NEXT_PUBLIC_API_BASE ?? 'http://localhost:8000/api'

function Badge({ label, value }: { label: string; value: string | number | boolean | null | undefined }) {
  return (
    <span className="inline-flex gap-1.5 rounded-lg border border-slate-700 bg-slate-800 px-3 py-1 text-xs">
      <span className="text-slate-400">{label}</span>
      <span className="font-semibold text-white">{String(value ?? 'N/A')}</span>
    </span>
  )
}

function AlertBadge({ type, confidence }: { type: string; confidence: number }) {
  return (
    <div className="flex items-center gap-2 rounded-lg border border-amber-700/50 bg-amber-950/40 px-3 py-2 text-xs text-amber-300">
      <span className="font-bold">⚠ POSSIBLE FLAG</span>
      <span>{type.replace(/_/g, ' ')}</span>
      <span className="ml-auto text-amber-500">{(confidence * 100).toFixed(0)}% conf</span>
      <span className="ml-2 rounded bg-amber-900/60 px-1.5 py-0.5 text-amber-400">Human review required</span>
    </div>
  )
}

export default function UploadForm() {
  const [file, setFile] = useState<File | null>(null)
  const [wrId, setWrId] = useState<string>('')
  const [report, setReport] = useState<PlayReport | null>(null)
  const [loading, setLoading] = useState(false)
  const [error, setError] = useState<string | null>(null)

  const onSubmit = async (event: React.FormEvent<HTMLFormElement>) => {
    event.preventDefault()
    if (!file) return
    const formData = new FormData()
    formData.append('video', file)
    if (wrId) formData.append('target_wr_track_id', wrId)
    setLoading(true)
    setError(null)
    try {
      const res = await fetch(`${API_BASE}/plays/analyse`, { method: 'POST', body: formData })
      if (!res.ok) throw new Error(`API error ${res.status}`)
      const data = (await res.json()) as PlayReport
      setReport(data)
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Unknown error')
    } finally {
      setLoading(false)
    }
  }

  return (
    <section className="grid gap-6">
      {/* Upload form */}
      <form
        className="grid gap-4 rounded-2xl border border-slate-800 bg-slate-900/70 p-6"
        onSubmit={onSubmit}
      >
        <h2 className="text-lg font-semibold">Upload sideline film</h2>
        <label className="grid gap-1 text-sm text-slate-400">
          Clip (.mp4 or .mov)
          <input
            type="file"
            accept="video/mp4,video/quicktime,.mov"
            onChange={(e) => setFile(e.target.files?.[0] ?? null)}
            className="block w-full rounded-lg border border-slate-700 bg-slate-950 p-3 text-slate-200"
          />
        </label>
        <label className="grid gap-1 text-sm text-slate-400">
          Target WR track ID (optional)
          <input
            type="number"
            value={wrId}
            onChange={(e) => setWrId(e.target.value)}
            placeholder="e.g. 12"
            className="w-40 rounded-lg border border-slate-700 bg-slate-950 p-3 text-slate-200"
          />
        </label>
        {error && <p className="text-sm text-red-400">{error}</p>}
        <button
          type="submit"
          disabled={!file || loading}
          className="w-fit rounded-lg bg-emerald-500 px-6 py-2.5 font-semibold text-slate-950 hover:bg-emerald-400 disabled:opacity-50"
        >
          {loading ? 'Analysing…' : 'Upload and analyse'}
        </button>
      </form>

      {/* Results */}
      {report && (
        <div className="grid gap-5 rounded-2xl border border-slate-700 bg-slate-900/60 p-6">
          <div className="flex items-center justify-between">
            <h2 className="text-lg font-semibold">Pre-snap report</h2>
            <span className="rounded-full bg-slate-800 px-3 py-1 text-xs text-slate-400">{report.play_id}</span>
          </div>

          {/* Formation */}
          <div className="grid gap-2">
            <h3 className="text-sm font-medium text-slate-300">Formation</h3>
            <div className="flex flex-wrap gap-2">
              <Badge label="Label" value={report.formation.label} />
              <Badge label="Confidence" value={`${(report.formation.confidence * 100).toFixed(0)}%`} />
            </div>
          </div>

          {/* Motion event */}
          <div className="grid gap-2">
            <h3 className="text-sm font-medium text-slate-300">Primary motion event</h3>
            <div className="flex flex-wrap gap-2">
              <Badge label="Type" value={report.motion_event.motion_type} />
              <Badge label="Direction" value={report.motion_event.direction} />
              <Badge label="Track ID" value={report.motion_event.player_track_id} />
              <Badge label="Speed (yds/s)" value={report.motion_event.speed_yards_per_second} />
              <Badge label="Secs before snap" value={report.motion_event.start_seconds_before_snap} />
            </div>
          </div>

          {/* Target receiver */}
          <div className="grid gap-2">
            <h3 className="text-sm font-medium text-slate-300">Target receiver</h3>
            <div className="flex flex-wrap gap-2">
              <Badge label="Track ID" value={report.target_receiver.track_id} />
              <Badge label="Alignment" value={report.target_receiver.alignment} />
              <Badge label="On-line" value={report.target_receiver.on_line_estimate} />
              <Badge label="Motion" value={report.target_receiver.motion} />
            </div>
          </div>

          {/* Alerts */}
          {report.alerts.length > 0 && (
            <div className="grid gap-2">
              <h3 className="text-sm font-medium text-amber-400">Possible flag alerts — not official rulings</h3>
              <div className="grid gap-2">
                {report.alerts.map((a, i) => (
                  <AlertBadge key={i} type={a.type} confidence={a.confidence} />
                ))}
              </div>
            </div>
          )}
        </div>
      )}
    </section>
  )
}
