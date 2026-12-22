import { ResponsivePageLayout } from '@/components/ResponsivePage'
import { RouteSelect } from '@/components/RouteSelect/RouteSelect'
import { StyledPaper } from '@/components/StyledPaper'
import { AggregateDataOptions } from '@/features/data/aggregate/components/aggregateDataOptions'
import AggregateResults from '@/features/data/aggregate/components/aggregateResults'
import { useAggregateOptionsHandler } from '@/features/data/aggregate/handlers/aggregateDataHandler'
import transformAggregateData from '@/features/data/aggregate/transformers/aggregateTransformer'
import { TransformedAggregateData } from '@/features/data/aggregate/types/aggregateData'
import { LoadingButton } from '@mui/lab'
import { Alert, Box, Typography } from '@mui/material'
import { RefObject, createRef, useEffect, useRef, useState } from 'react'

const AggregateCharts = () => {
  const handler = useAggregateOptionsHandler()
  const [areRefsReady, setAreRefsReady] = useState(false)
  const [chartData, setChartData] = useState<TransformedAggregateData>()
  const chartRefs = useRef<RefObject<HTMLDivElement>[]>([])

  useEffect(() => {
    setAreRefsReady(false)
    if (!chartData) {
      return
    }
    const dataLength = chartData.data.charts.length
    chartRefs.current = new Array(dataLength).fill(null).map(() => createRef())

    setAreRefsReady(chartRefs.current.length === dataLength)
  }, [chartData])

  useEffect(() => {
    setChartData(
      handler.result ? transformAggregateData(handler.result) : undefined
    )
  }, [handler.result])

  return (
    <ResponsivePageLayout title={'Aggregate Charts'}>
      <Box
        sx={{
          display: 'flex',
          gap: 2,
          flexWrap: 'wrap',
        }}
      >
        <StyledPaper
          sx={{
            padding: 3,
            flexGrow: 1,
            maxWidth: '950px',
            display: 'flex',
            flexDirection: 'column',
          }}
        >
          <RouteSelect handler={handler} hasLocationMap />
          {handler.addLocationErrorMessage && (
            <Alert severity="error" sx={{ mt: 2 }}>
              {handler.addLocationErrorMessage}
            </Alert>
          )}
        </StyledPaper>
        <AggregateDataOptions handler={handler} />
      </Box>
      <Box
        sx={{
          display: 'flex',
          justifyContent: 'flexStart',
          margin: '20px 0',
        }}
      >
        <LoadingButton
          variant="contained"
          onClick={handler.handleRunAnalysis}
          sx={{ margin: '20px 0', padding: '10px' }}
          loading={handler.isLoading}
          disabled={!!handler.validationMessage}
        >
          Run Analysis
        </LoadingButton>
        {handler.validationMessage && (
          <Typography
            variant="body2"
            color="text.secondary"
            sx={{ alignSelf: 'center', ml: 2 }}
          >
            {handler.validationMessage}
          </Typography>
        )}
      </Box>
      {handler.errorMessage && (
        <Alert severity="error" sx={{ mb: 2 }}>
          {handler.errorMessage}
        </Alert>
      )}
      {handler.noDataFound && (
        <Alert severity="info" sx={{ mb: 2 }}>
          No data was found for these options.
        </Alert>
      )}
      <Box>
        {/* Run Analysis clears the last charts a render before the refs reset. */}
        {areRefsReady && chartData && (
          <AggregateResults refs={chartRefs.current} chartData={chartData} />
        )}
      </Box>
    </ResponsivePageLayout>
  )
}

export default AggregateCharts
