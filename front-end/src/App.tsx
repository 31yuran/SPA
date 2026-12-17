import { useEffect, useState } from 'react'
import { fetchComments } from './api/commentsApi'

function App() {
  const [status, setStatus] = useState<'loading' | 'ok' | 'error'>('loading')
  const [details, setDetails] = useState('Проверка подключения к API...')

  useEffect(() => {
    const controller = new AbortController()

    fetchComments({ page: 1, pageSize: 25 }, controller.signal)
      .then((result) => {
        setStatus('ok')
        setDetails(
          `API подключён: всего корневых комментариев — ${result.totalCount}`,
        )
      })
      .catch((error: unknown) => {
        if (controller.signal.aborted) {
          return
        }
        setStatus('error')
        const message =
          error instanceof Error ? error.message : 'Неизвестная ошибка'
        setDetails(`Не удалось подключиться к API: ${message}`)
      })

    return () => controller.abort()
  }, [])

  return (
    <main className="container">
      <h1>SPA Комментарии</h1>
      <p data-status={status}>{details}</p>
    </main>
  )
}

export default App
