import {
  Button,
  Dialog,
  DialogActions,
  DialogContent,
  DialogContentText,
  DialogTitle,
} from '@mui/material'
import { useRouter } from 'next/router'
import { useEffect, useRef, useState } from 'react'

/** The page part of an address, without its query or hash. */
const pathOf = (url: string) => url.split(/[?#]/)[0]

/**
 * Asks before leaving the page while there are unsaved edits: on links to
 * other pages, on Back and Forward, and when refreshing or closing the tab.
 * Changing only the query or the hash doesn't ask.
 * Returns the dialog to render.
 */
export const useLeaveWarning = (hasUnsavedEdits: boolean) => {
  const router = useRouter()
  // Where the person asked to go, and whether they asked with Back or Forward.
  const [pendingLeave, setPendingLeave] = useState<{
    url: string
    isHistoryStep: boolean
  } | null>(null)
  // Set once the person chooses to leave, so the navigation that starts isn't stopped again.
  const isLeaving = useRef(false)

  useEffect(() => {
    if (!hasUnsavedEdits) return

    const leavesPage = (url: string) =>
      !isLeaving.current && pathOf(url) !== pathOf(router.asPath)

    const onBeforeUnload = (event: BeforeUnloadEvent) => {
      event.preventDefault()
      // Some browsers ask only when this is set.
      event.returnValue = ''
    }

    const onRouteChangeStart = (url: string) => {
      if (!leavesPage(url)) return
      setPendingLeave({ url, isHistoryStep: false })
      // Next stops a navigation only when a routeChangeStart listener throws.
      throw new Error('Navigation stopped to keep unsaved edits.')
    }

    router.beforePopState(({ as }) => {
      if (!leavesPage(as)) return true
      setPendingLeave({ url: as, isHistoryStep: true })
      // The browser has already moved to the other page's address; put this page's back.
      void router.push(router.asPath, undefined, {
        shallow: true,
        scroll: false,
      })
      return false
    })
    window.addEventListener('beforeunload', onBeforeUnload)
    router.events.on('routeChangeStart', onRouteChangeStart)

    return () => {
      router.beforePopState(() => true)
      window.removeEventListener('beforeunload', onBeforeUnload)
      router.events.off('routeChangeStart', onRouteChangeStart)
    }
  }, [hasUnsavedEdits, router])

  const cancel = () => setPendingLeave(null)

  const proceed = () => {
    const leave = pendingLeave
    setPendingLeave(null)
    if (!leave) return
    isLeaving.current = true
    if (leave.isHistoryStep) {
      // This page's address went back on top of the one asked for, so one step back reaches it. After Back that adds no history entry; after Forward, this page is left as a Forward step.
      router.back()
      return
    }
    void router.push(leave.url).finally(() => {
      isLeaving.current = false
    })
  }

  return (
    <Dialog
      open={pendingLeave !== null}
      onClose={cancel}
      aria-labelledby="leave-warning-title"
    >
      <DialogTitle id="leave-warning-title">Unsaved Changes</DialogTitle>
      <DialogContent>
        <DialogContentText>
          There are unsaved changes. Continue without saving?
        </DialogContentText>
      </DialogContent>
      <DialogActions>
        <Button onClick={cancel} color="inherit">
          Cancel
        </Button>
        <Button variant="contained" onClick={proceed}>
          Proceed
        </Button>
      </DialogActions>
    </Dialog>
  )
}
