import { ResponsivePageLayout } from '@/components/ResponsivePage'
import { PageNames, useViewPage } from '@/features/identity/pagesCheck'
import { useSystemSettings } from '@/features/systemSettings/api/systemSettings'
import SystemSettingsWorkbench from '@/features/systemSettings/components/SystemSettingsWorkbench'
import { Box, CircularProgress, Typography } from '@mui/material'

const SystemSettings = () => {
  const pageAccess = useViewPage(PageNames.SystemSettings)
  const { data, isLoading, isError } = useSystemSettings()

  if (pageAccess.isLoading) {
    return
  }

  return (
    // The page's description sits close under the title, so the title's usual space below is left off.
    <ResponsivePageLayout title="System Settings" noBottomMargin>
      <Box sx={{ mt: 1 }}>
        {isLoading ? (
          <Box
            sx={{
              display: 'flex',
              flexDirection: 'column',
              alignItems: 'center',
              gap: 1,
              py: 4,
            }}
          >
            <CircularProgress size={24} />
            <Typography variant="body2" color="text.secondary">
              Loading system settings…
            </Typography>
          </Box>
        ) : !data ? (
          <Typography color="error">
            System settings could not be loaded.
          </Typography>
        ) : (
          // A failed reload keeps the settings already loaded, so the editor and its unsaved edits stay.
          <>
            {isError && (
              <Typography variant="body2" color="error" sx={{ mb: 1 }}>
                Settings couldn&apos;t be refreshed, so what&apos;s shown may be
                out of date.
              </Typography>
            )}
            <SystemSettingsWorkbench settings={data.value ?? []} />
          </>
        )}
      </Box>
    </ResponsivePageLayout>
  )
}

export default SystemSettings
