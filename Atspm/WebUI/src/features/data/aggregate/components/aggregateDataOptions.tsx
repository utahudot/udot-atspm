import { StyledComponentHeader } from '@/components/HeaderStyling/StyledComponentHeader'
import CustomSelect from '@/components/customSelect'
import { SingularListDataItems } from '@/components/customSelect/CustomSelect'
import SelectDateTime from '@/components/selectTimeSpan'
import {
  Box,
  Button,
  Checkbox,
  FormControl,
  FormControlLabel,
  Grid,
  Paper,
  Radio,
  RadioGroup,
  SelectChangeEvent,
  Slider,
  Typography,
} from '@mui/material'
import { useId } from 'react'
import { AggregateOptionsHandler } from '../handlers/aggregateDataHandler'
import {
  MetricTypeOptionsList,
  binSizeMarks,
  chartTypeOptions,
  directionFilterOptions,
} from '../types/aggregateOptionsData'
import { AggregateRangeCalendar } from './AggregateRangeCalendar'
import { AggregateTypeSelect } from './aggregateTypeSelect'

interface props {
  handler: AggregateOptionsHandler
}

const directionFilter = directionFilterOptions.map(
  (direction) => direction.label
)

const daysOfWeekList: string[] = [
  'Sunday',
  'Monday',
  'Tuesday',
  'Wednesday',
  'Thursday',
  'Friday',
  'Saturday',
]

// A titled grid of checkboxes, several to a row, for one kind of filter.
// labels, when given, are shown in place of items, which screen readers still
// read out.
const FilterChecks = ({
  header,
  items,
  labels = items,
  selected,
  onChange,
  columns = 2,
  disabled,
}: {
  header: string
  items: string[]
  labels?: string[]
  selected: number[]
  onChange(selected: number[]): void
  columns?: number
  disabled?: boolean
}) => {
  const headerId = useId()
  return (
    <Box role="group" aria-labelledby={headerId}>
      <Box id={headerId}>
        <StyledComponentHeader header={header} />
      </Box>
      <Box
        sx={{
          display: 'grid',
          gridTemplateColumns: `repeat(${columns}, minmax(0, 1fr))`,
          px: 1,
          pb: 1,
        }}
      >
        {items.map((item, index) => (
          <FormControlLabel
            key={item}
            sx={{ mx: 0 }}
            disabled={disabled}
            control={
              <Checkbox
                size="small"
                inputProps={{ 'aria-label': item }}
                checked={selected.includes(index)}
                onChange={(e) =>
                  onChange(
                    e.currentTarget.checked
                      ? [...selected, index]
                      : selected.filter((other) => other !== index)
                  )
                }
              />
            }
            label={<Typography variant="body2">{labels[index]}</Typography>}
          />
        ))}
      </Box>
    </Box>
  )
}

export const AggregateDataOptions = ({ handler }: props) => {
  const renderSelect = (
    label: string,
    name: string,
    data: SingularListDataItems[],
    onEdit: (val: any) => void,
    value: string | number
  ) => {
    return (
      <CustomSelect
        label={label}
        name={name}
        data={data}
        onChange={(e) => onEdit(e.target.value)}
        displayProperty="label"
        value={value}
        fullWidth
        sx={{
          marginRight: 2,
          marginBottom: 1,
          minWidth: '226px',
        }}
      />
    )
  }

  // const renderAggregateSelect = (
  //   label: string,
  //   name: string,
  //   data: GroupedListDataItems[],
  //   onEdit: (val: any) => void,
  //   value: string
  // ) => {
  //   return (
  //     <AggregateTypeSelect
  //       label={label}
  //       name={name}
  //       data={data}
  //       displayProperty="label"
  //       onChange={(e) => onEdit(e.target.value)}
  //       value={value}
  //     />
  //   )
  // }

  // const renderCountCheckbox = () => {
  //   return (
  //     <Box sx={{ padding: '10px', paddingLeft: '20%', minWidth: '250px' }}>
  //       <FormControlLabel
  //         control={
  //           <Checkbox
  //             checked={handler.eventChecked}
  //             onChange={handler.changeEventChecked}
  //             name="showEventCounts"
  //           />
  //         }
  //         label="Show Event Counts"
  //       />
  //     </Box>
  //   )
  // }

  const renderBinSizeSlider = () => {
    return (
      <Box sx={{ paddingLeft: '5%', paddingRight: '5%', minWidth: '200px' }}>
        <label
          id="bin-size-slider-label"
          htmlFor="bin-size-slider"
          style={{ fontWeight: 'bold', marginBottom: '6px' }}
        >
          Bin Size
        </label>
        <Slider
          id="bin-size-slider"
          aria-labelledby="bin-size-slider-label"
          value={handler.binSize}
          onChange={(e, val) => handler.changeBinSize(val as number)}
          marks={binSizeMarks}
          step={null}
          min={binSizeMarks[0].value}
          max={binSizeMarks[binSizeMarks.length - 1].value}
        />
        {handler.wholeDaysOnly && (
          <Typography variant="caption" color="text.secondary">
            Month uses whole days on every day.
          </Typography>
        )}
      </Box>
    )
  }

  const renderAggregationTypeSelector = () => {
    return (
      <Box sx={{ paddingLeft: '5%', paddingRight: '15%', minWidth: '200px' }}>
        <Typography sx={{ fontWeight: 'bold' }}>Aggregation Type</Typography>
        <FormControl component="fieldset">
          <RadioGroup
            row
            value={handler.averageOrSum}
            onChange={(e, value) =>
              handler.changeAverageOrSum(Number.parseInt(value))
            }
          >
            <FormControlLabel value={0} control={<Radio />} label="Sum" />
            <FormControlLabel value={1} control={<Radio />} label="Average" />
          </RadioGroup>
        </FormControl>
      </Box>
    )
  }
  const handleAggregateChange = (e: SelectChangeEvent<unknown>) => {
    handler.changeMetricType(e.target.value)
  }
  const renderAggregateChartOptions = () => {
    return (
      <Paper>
        <StyledComponentHeader header="Chart Options" />
        <Box sx={{ px: 3, pt: 2, pb: 3 }}>
          <Grid container columns={14}>
            <Grid item xs={7}>
              <AggregateTypeSelect
                label={'Metric Type'}
                name={'MetricType'}
                data={MetricTypeOptionsList}
                displayProperty="label"
                onChange={handleAggregateChange}
                value={handler.metricType}
              />
            </Grid>
            <Grid item xs={7}>
              {renderSelect(
                'X-Axis',
                'X-Axis',
                handler.availableXAxisOptions,
                handler.changeXAxisType,
                handler.xAxisType
              )}
            </Grid>
            {/* May add later depending for requirements for aggregation*/}
            {/* <Grid item md={4} lg={4} xl={4}>
            {renderSelect(
              'Detection Type',
              'DetectionType',
              detectionTypes,
              handler.changeDetectionType,
              handler.detectionType
            )}
          </Grid> */}
            <Grid item xs={7}>
              {renderSelect(
                'Chart Type',
                'ChartType',
                chartTypeOptions,
                handler.changeVisualChartType,
                handler.visualChartType
              )}
            </Grid>
            <Grid item xs={7}>
              {renderSelect(
                'Y-Axis',
                'Y-Axis',
                handler.availableYAxisOptions,
                handler.changeYAxisType,
                handler.yAxisType
              )}
            </Grid>
            {/* <Grid item md={4} lg={4} xl={4}>
            {renderCountCheckbox()}
          </Grid> */}
            <Grid item xs={7}>
              {renderBinSizeSlider()}
            </Grid>
            <Grid item xs={7}>
              {renderAggregationTypeSelector()}
            </Grid>
          </Grid>
        </Box>
      </Paper>
    )
  }

  return (
    <Box
      sx={{
        display: 'flex',
        flexDirection: 'column',
        maxWidth: '900px',
        gap: 2,
      }}
    >
      {/* Headed like the Days and Filters cards, with Reset in the heading. */}
      <Paper>
        <StyledComponentHeader
          header="Dates"
          action={
            <Button size="small" sx={{ my: -0.5 }} onClick={handler.resetDates}>
              Reset
            </Button>
          }
        />
        <Box sx={{ display: 'flex', gap: 2, px: 3, pt: 2, pb: 2 }}>
          <Box sx={{ flex: 1, minWidth: 0 }}>
            <SelectDateTime
              dateFormat={'MMM dd, yyyy'}
              views={['year', 'month', 'day']}
              startDateTime={handler.startDateTime}
              endDateTime={handler.endDateTime}
              changeStartDate={handler.changeStartDate}
              changeEndDate={handler.changeEndDate}
              hideSameDay
              timePeriod={true}
              timePeriodDisabled={handler.wholeDaysOnly}
              startTimePeriod={handler.startTime}
              endTimePeriod={handler.endTime}
              changeStartTimePeriod={handler.changeStartTime}
              changeEndTimePeriod={handler.changeEndTime}
              noCalendar
              hideReset
            />
          </Box>
          <AggregateRangeCalendar
            startDateTime={handler.startDateTime}
            endDateTime={handler.endDateTime}
            changeStartDate={handler.changeStartDate}
            changeEndDate={handler.changeEndDate}
            locationIdentifiers={handler.updatedLocations
              .filter((location) => !location.exclude)
              .map((location) => location.locationIdentifier)}
            metricType={handler.metricType}
          />
        </Box>
      </Paper>

      {/* Filters drops below when the window is too narrow for both. */}
      <Box sx={{ display: 'flex', flexWrap: 'wrap', gap: 2 }}>
        <Box
          sx={{
            flex: '1 1 560px',
            minWidth: 0,
            display: 'flex',
            flexDirection: 'column',
            gap: 2,
          }}
        >
          {renderAggregateChartOptions()}
          <Paper>
            <FilterChecks
              header="Days"
              items={daysOfWeekList}
              labels={daysOfWeekList.map((day) => day.slice(0, 2))}
              selected={handler.selectedDays}
              onChange={handler.changeSelectedDays}
              columns={7}
              disabled={handler.wholeDaysOnly}
            />
          </Paper>
        </Box>
        <Paper sx={{ flex: '1 1 300px' }}>
          <FilterChecks
            header="Directional Filters"
            items={directionFilter}
            selected={handler.selectedDirections}
            onChange={handler.changeSelectedDirections}
          />
          <FilterChecks
            header="Movement Filters"
            items={handler.movementTypes.map(
              (movementType) => movementType.label
            )}
            selected={handler.selectedMovements}
            onChange={handler.changeSelectedMovements}
          />
        </Paper>
      </Box>
    </Box>
  )
}
