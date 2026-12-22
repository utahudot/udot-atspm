import { LocationHandler } from '@/components/handlers/locationHandler'
import {
  RouteHandler,
  useRouteHandler,
} from '@/components/handlers/routeHandler'
import { getChartErrorMessage } from '@/features/charts/components/chartsContainer/getChartErrorMessage'
import { fetchLocation } from '@/features/locations/api'
import { LocationExpanded } from '@/features/locations/types'
import { useMovementTypeOptions } from '@/features/locations/utils/useMovementTypeOptions'
import { useGetRouteWithExpandedLocations } from '@/features/routes/api/getRouteWithExpandedLocations'
import { DateTimeProps, TimeOnlyProps } from '@/types/TimeProps'
import { dateToTimestamp } from '@/utils/dateTime'
import { startOfToday, subDays } from 'date-fns'
import { useEffect, useRef, useState } from 'react'
import { useQueryClient } from 'react-query'
import { usePostAggregateData } from '../../api/getAggregateData'
import { AggregateApiData } from '../types/aggregateApiData'
import { AggregateData } from '../types/aggregateData'
import {
  AggregationType,
  MetricTypeOptionsList,
  YAxisOptions,
  binSizeMarks,
  chartTypeOptions,
  directionFilterOptions,
  getValidAxes,
  getXAxisOptions,
  getYAxisOptions,
  xAxisOptions,
} from '../types/aggregateOptionsData'
import {
  createFilterDirections,
  createFilterMovements,
  createTimeOptions,
  getCheckedMovementPositions,
  getExcludedMovementNumbers,
  getTimeValidationMessage,
  usesWholeDays,
} from './aggregateRequest'
import { toAggregateCharts } from './aggregateResponse'
import {
  ExpandLocationHandler,
  useExpandLocationHandler,
} from './expandLocationHandler'

// The options a result was requested with, so its chart still matches it when
// the options change while it loads.
export interface AggregateChartSettings {
  metricType: string
  averageOrSum: number
  xAxisType: number
  yAxisType: number
  visualChartType: string
  startDateTime: Date
  endDateTime: Date
}

export interface AggregateResult {
  charts: AggregateData[]
  settings: AggregateChartSettings
}

export interface AggregateOptionsHandler
  extends DateTimeProps,
    TimeOnlyProps,
    RouteHandler,
    LocationHandler,
    ExpandLocationHandler {
  result: AggregateResult | null
  selectedDays: number[]
  selectedDirections: number[]
  movementTypes: { number: number; label: string }[]
  // Checkbox positions in movementTypes.
  selectedMovements: number[]
  metricType: string
  binSize: number
  averageOrSum: number
  xAxisType: number
  yAxisType: number
  detectionType: string
  visualChartType: string
  availableXAxisOptions: typeof xAxisOptions
  availableYAxisOptions: typeof YAxisOptions
  validationMessage: string | null
  // Start Time, End Time and Days don't apply to this Bin Size.
  wholeDaysOnly: boolean
  isLoading: boolean
  errorMessage: string | null
  // Why the last Add Location didn't add its location, shown by the list.
  addLocationErrorMessage: string | null
  noDataFound: boolean
  // A route or an added location is still on its way.
  locationsLoading: boolean
  changeSelectedDays(days: number[]): void
  changeSelectedDirections(directions: number[]): void
  changeSelectedMovements(movements: number[]): void
  changeMetricType(metricType: string): void
  changeBinSize(binSize: number): void
  changeAverageOrSum(value: number): void
  changeXAxisType(value: number): void
  changeYAxisType(value: number): void
  changeDetectionType(value: string): void
  changeVisualChartType(value: 'line' | 'bar'): void
  handleRunAnalysis(): void
  // Puts the dates and times back to what the page opens with.
  resetDates(): void
}

// What the page opens with: the last 7 complete days, all day. Today has no
// aggregated data yet.
const startingDates = () => ({
  start: subDays(startOfToday(), 7),
  end: startOfToday(),
  time: startOfToday(),
})

export const useAggregateOptionsHandler = (): AggregateOptionsHandler => {
  const [startDateTime, setStartDateTime] = useState(
    () => startingDates().start
  )
  const [endDateTime, setEndDateTime] = useState(() => startingDates().end)
  const [startTime, setStartTime] = useState(() => startingDates().time)
  const [endTime, setEndTime] = useState(() => startingDates().time)
  const [selectedDays, setSelectedDays] = useState<number[]>([1, 2, 3, 4, 5])
  // Checkbox positions, all checked to start.
  const [selectedDirections, setSelectedDirections] = useState<number[]>(
    directionFilterOptions.map((_, index) => index)
  )
  const movementTypes = useMovementTypeOptions()
  const [excludedMovements, setExcludedMovements] = useState<number[]>([])
  const selectedMovements = getCheckedMovementPositions(
    movementTypes,
    excludedMovements
  )
  const [metricType, setMetricType] = useState<string>('')
  const [xAxisType, setXAxisType] = useState<number>(xAxisOptions[0].id)
  const [yAxisType, setYAxisType] = useState<number>(YAxisOptions[0].id)
  const [detectionType, setDetectionType] = useState<string>('')
  const [visualChartType, setVisualChartType] = useState<'line' | 'bar'>(
    chartTypeOptions[0].id
  )
  const [binSize, setBinSize] = useState<number>(binSizeMarks[0].value)
  // Locations Add Location was clicked for that haven't loaded yet, so
  // Remove can cancel one still on its way.
  const pendingAdds = useRef(new Set<string>())
  // How many of those there are, kept as state so the list can say it's
  // loading. Updated after every change to pendingAdds.
  const [pendingAddCount, setPendingAddCount] = useState(0)
  const syncPendingAdds = () => setPendingAddCount(pendingAdds.current.size)
  const queryClient = useQueryClient()
  const [averageOrSum, setAverageOrSum] = useState<number>(0)
  const [selectedLocations, setSelectedLocations] = useState<
    LocationExpanded[]
  >([])
  const [result, setResult] = useState<AggregateResult | null>(null)
  const [errorMessage, setErrorMessage] = useState<string | null>(null)
  const [addLocationErrorMessage, setAddLocationErrorMessage] = useState<
    string | null
  >(null)
  const [noDataFound, setNoDataFound] = useState(false)
  const [routeExpandedLocations, setRouteExpandedLocations] = useState<
    LocationExpanded[]
  >([])
  const postMutation = usePostAggregateData()
  const routeHandler = useRouteHandler()
  const {
    data: routeWithExpandedLocations,
    refetch: refectRouteExpanded,
    status: routeStatus,
    isFetching: isFetchingRoute,
  } = useGetRouteWithExpandedLocations({
    routeId: routeHandler.routeId,
    includeLocationDetail: true,
  })
  const expandedLocationsHandler = useExpandLocationHandler({
    locations: selectedLocations,
    setSelectedLocations,
  })

  const getAggregateTypeEnumValue = (enumString: string): number => {
    if (Object.values(AggregationType).includes(enumString)) {
      // Type assertion to tell TypeScript that enumString is a valid member of AggregationType
      return AggregationType[enumString as keyof typeof AggregationType]
    }
    return 0
  }

  const getDataTypeValue = (aggregateVal: string, dataVal: string): number => {
    let dataTypeIndex = 0
    MetricTypeOptionsList.forEach(
      (metricType) =>
        metricType.id === aggregateVal &&
        metricType.options.forEach((option, index) => {
          if (option.id === dataVal) {
            dataTypeIndex = index
          }
        })
    )
    return dataTypeIndex
  }

  const timeInputs = {
    startDateTime,
    endDateTime,
    startTime,
    endTime,
    selectedDays,
    binSize,
  }

  const getValidationMessage = (): string | null => {
    if (!expandedLocationsHandler.updatedLocations.length)
      return 'Select at least one location.'
    if (!metricType) return 'Select a Metric Type.'
    return getTimeValidationMessage(timeInputs)
  }

  const createAggregateObject = (): AggregateApiData => {
    const locationIdentifiers = selectedLocations.map(
      (location) => location.locationIdentifier
    )
    const metric = metricType.split('-')
    const aggregationType = getAggregateTypeEnumValue(metric[0])
    const dataType = getDataTypeValue(metric[0], metric[1])

    const timeOptions = createTimeOptions(timeInputs)
    const filterDirections = createFilterDirections(selectedDirections)
    const filterMovements = createFilterMovements(
      movementTypes,
      excludedMovements
    )

    return {
      locationIdentifiers,
      start: dateToTimestamp(startDateTime),
      end: dateToTimestamp(endDateTime),
      aggregationType,
      dataType,
      timeOptions,
      selectedAggregationType: averageOrSum,
      selectedXAxisType: xAxisType,
      selectedSeries: yAxisType,
      locations: expandedLocationsHandler.updatedLocations,
      filterDirections,
      filterMovements,
    }
  }

  const handleSubmit = async () => {
    setErrorMessage(null)
    setNoDataFound(false)
    setResult(null)
    try {
      const aggregateObject: AggregateApiData = createAggregateObject()
      const settings: AggregateChartSettings = {
        metricType,
        averageOrSum,
        xAxisType,
        yAxisType,
        visualChartType,
        startDateTime,
        endDateTime,
      }
      const charts = toAggregateCharts(
        await postMutation.mutateAsync(aggregateObject)
      ).filter((chart) =>
        chart.series.some((series) => series.dataPoints.length > 0)
      )
      setNoDataFound(charts.length === 0)
      setResult(charts.length ? { charts, settings } : null)
    } catch (error) {
      setErrorMessage(getChartErrorMessage(error))
    }
  }

  useEffect(() => {
    if (routeHandler.routeId) {
      // The route replaces the list, adds still loading included.
      pendingAdds.current.clear()
      syncPendingAdds()
      setAddLocationErrorMessage(null)
      setSelectedLocations([])
      setRouteExpandedLocations([])
      refectRouteExpanded()
    }
  }, [refectRouteExpanded, routeHandler.routeId])

  useEffect(() => {
    if (routeExpandedLocations && routeExpandedLocations.length > 0) {
      // Checked against the list as it is when this lands, since an Add
      // Location may have landed first.
      setSelectedLocations((prev) => [
        ...prev,
        ...routeExpandedLocations.filter(
          (location) =>
            !prev.some(
              (selected) =>
                selected.locationIdentifier === location.locationIdentifier
            )
        ),
      ])
      setRouteExpandedLocations([])
    }
  }, [routeExpandedLocations])

  useEffect(() => {
    if (routeStatus === 'success' && routeWithExpandedLocations) {
      const locationsExpandedData = routeWithExpandedLocations.routeLocations
      setRouteExpandedLocations(locationsExpandedData)
    }
  }, [routeStatus, routeWithExpandedLocations])

  // Each click loads its own location, so clicks that overlap each add theirs.
  const addLocation = async (location: {
    id: number | string
    locationIdentifier: string
  }) => {
    const identifier = location.locationIdentifier
    pendingAdds.current.add(identifier)
    syncPendingAdds()
    setAddLocationErrorMessage(null)
    try {
      const { value: versions } = await fetchLocation(queryClient, location.id)
      const stillWanted = pendingAdds.current.delete(identifier)
      syncPendingAdds()
      if (!stillWanted || !versions?.length) {
        return
      }
      setSelectedLocations((prevArr) =>
        prevArr.some((l) => l.locationIdentifier === identifier)
          ? prevArr
          : [...prevArr, ...versions]
      )
    } catch (error) {
      // An add cancelled by Remove or a route, or a repeat click sharing the
      // same load, stays quiet.
      const stillWanted = pendingAdds.current.delete(identifier)
      syncPendingAdds()
      if (stillWanted) {
        setAddLocationErrorMessage(
          `Location ${identifier} couldn't be loaded: ${getChartErrorMessage(error)}`
        )
      }
    }
  }

  const changeAxes = (
    nextMetricType: string,
    nextXAxisType: number,
    nextBinSize: number
  ) => {
    const axes = getValidAxes(
      nextMetricType,
      nextXAxisType,
      yAxisType,
      nextBinSize
    )
    setXAxisType(axes.xAxisType)
    setYAxisType(axes.yAxisType)
  }

  const component: AggregateOptionsHandler = {
    ...expandedLocationsHandler,
    // The location picker keeps its own choice; Add Location adds it
    // straight to the list.
    location: null,
    ...routeHandler,
    changeLocation(location) {
      if (location) {
        addLocation(location)
      }
    },
    deleteLocation(location) {
      pendingAdds.current.delete(location.locationIdentifier)
      syncPendingAdds()
      expandedLocationsHandler.deleteLocation(location)
    },
    result,
    startDateTime,
    endDateTime,
    startTime,
    endTime,
    selectedDays,
    selectedDirections,
    movementTypes,
    selectedMovements,
    metricType,
    binSize,
    averageOrSum,
    xAxisType,
    yAxisType,
    detectionType,
    visualChartType,
    availableXAxisOptions: getXAxisOptions(metricType, binSize),
    availableYAxisOptions: getYAxisOptions(metricType, xAxisType),
    validationMessage: getValidationMessage(),
    wholeDaysOnly: usesWholeDays(binSize),
    isLoading: postMutation.isLoading,
    errorMessage,
    addLocationErrorMessage,
    noDataFound,
    locationsLoading: pendingAddCount > 0 || isFetchingRoute,
    handleRunAnalysis: () => {
      handleSubmit()
    },
    resetDates() {
      const dates = startingDates()
      setStartDateTime(dates.start)
      setEndDateTime(dates.end)
      setStartTime(dates.time)
      setEndTime(dates.time)
    },
    changeSelectedDays(days) {
      setSelectedDays(days)
    },
    changeSelectedDirections(directions) {
      setSelectedDirections(directions)
    },
    changeSelectedMovements(positions) {
      setExcludedMovements(getExcludedMovementNumbers(movementTypes, positions))
    },
    changeStartDate: (date) => {
      setStartDateTime(date)
    },
    changeEndDate: (date) => {
      setEndDateTime(date)
    },
    changeStartTime: (date) => {
      setStartTime(date)
    },
    changeEndTime: (date) => {
      setEndTime(date)
    },
    changeMetricType(metricType) {
      setMetricType(metricType)
      changeAxes(metricType, xAxisType, binSize)
    },
    changeBinSize(binSize) {
      setBinSize(binSize)
      changeAxes(metricType, xAxisType, binSize)
    },
    changeXAxisType(value) {
      changeAxes(metricType, value, binSize)
    },
    changeYAxisType(value) {
      setYAxisType(value)
    },
    changeDetectionType(value) {
      setDetectionType(value)
    },
    changeVisualChartType(value) {
      setVisualChartType(value)
    },
    changeAverageOrSum(value) {
      setAverageOrSum(value)
    },
  }

  return component
}
