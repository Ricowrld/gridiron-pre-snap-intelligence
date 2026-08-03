import UploadForm from '@/components/upload-form'

export default function HomePage() {
  return (
    <main className="mx-auto flex min-h-screen max-w-5xl flex-col gap-8 px-6 py-10">
      <section className="space-y-3">
        <h1 className="text-4xl font-bold">Gridiron Pre-Snap Intelligence</h1>
        <p className="max-w-3xl text-slate-300">
          Upload sideline film, calibrate the line of scrimmage, review pre-snap motion,
          and export structured play intelligence for receiver study.
        </p>
      </section>
      <UploadForm />
    </main>
  )
}
