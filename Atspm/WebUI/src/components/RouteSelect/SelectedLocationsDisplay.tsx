import {
  ExpandApproachForAggregation,
  ExpandLocationForAggregation,
  ExpandLocationHandler,
} from '@/features/data/aggregate/handlers/expandLocationHandler'
import DeleteIcon from '@mui/icons-material/DeleteOutlined'
import KeyboardArrowDownIcon from '@mui/icons-material/KeyboardArrowDown'
import KeyboardArrowUpIcon from '@mui/icons-material/KeyboardArrowUp'
import {
  Box,
  Checkbox,
  CircularProgress,
  FormControlLabel,
  IconButton,
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableRow,
  Typography,
} from '@mui/material'
import { styled } from '@mui/material/styles'

const CheckboxCell = styled(TableCell)({
  width: '10%',
  paddingRight: 0,
  paddingLeft: 0,
  textAlign: 'right',
})

interface Props {
  handler: ExpandLocationHandler
  // A route or an added location is still on its way.
  loading?: boolean
}

const SelectedLocationsDisplay = ({ handler, loading }: Props) => {
  const renderDetectorCollapsibleRows = (
    location: ExpandLocationForAggregation,
    approach: ExpandApproachForAggregation
  ) => {
    return approach.detectors.map((detector, index) => (
      <TableRow key={index}>
        <TableCell></TableCell>
        <TableCell sx={{ minWidth: '180px' }}>
          {`Detector Channel: ${detector.detChannel} / Lane Number: ${detector.laneNumber} / Lane Type: ${detector.laneType}`}
        </TableCell>
        <CheckboxCell>
          <Checkbox
            checked={detector.exclude}
            onChange={() =>
              handler.updateDetectorExclude(location, approach, detector)
            }
          />
        </CheckboxCell>
        <TableCell />
      </TableRow>
    ))
  }

  const renderApproachCollapsibleRows = (
    location: ExpandLocationForAggregation
  ) => {
    return location.approaches.map((approach, index) => [
      <TableRow
        key={index}
        sx={{
          backgroundColor: '#f7f7f7', // Light gray background
        }}
      >
        <TableCell>
          <IconButton
            size="small"
            onClick={() => handler.updateApproachOpen(location, approach)}
          >
            {approach.open ? (
              <KeyboardArrowDownIcon />
            ) : (
              <KeyboardArrowUpIcon />
            )}
          </IconButton>
        </TableCell>
        <TableCell>{approach.description}</TableCell>
        <CheckboxCell>
          <Checkbox
            checked={approach.exclude}
            onChange={() => handler.updateApproachExclude(location, approach)}
          />
        </CheckboxCell>
        <TableCell />
      </TableRow>,
      approach.open && renderDetectorCollapsibleRows(location, approach),
    ])
  }

  const renderCollapsibleRows = () => {
    return handler.updatedLocations.map((location, index) => [
      <TableRow key={index}>
        <TableCell>
          <IconButton
            aria-label="collapse-button"
            size="small"
            onClick={() => handler.updateLocationOpen(location)}
          >
            {location.open ? (
              <KeyboardArrowDownIcon />
            ) : (
              <KeyboardArrowUpIcon />
            )}
          </IconButton>
        </TableCell>
        <TableCell component="th" scope="row" sx={{ fontWeight: 'bold' }}>
          {`${location.locationIdentifier} - ${location.primaryName} ${location.secondaryName}`}
        </TableCell>
        <CheckboxCell>
          <FormControlLabel
            control={
              <Checkbox
                checked={location.exclude}
                onChange={() => handler.updateLocationExclude(location)}
              />
            }
            aria-label="excludeLocation"
          />
        </CheckboxCell>
        <TableCell padding="none">
          <IconButton
            aria-label="Remove location"
            size="small"
            onClick={() => handler.deleteLocation(location)}
          >
            <DeleteIcon fontSize="small" />
          </IconButton>
        </TableCell>
      </TableRow>,
      location.open && renderApproachCollapsibleRows(location),
    ])
  }

  // Until a location is added, a note in the middle of the space the table
  // would fill, with no table around it.
  if (!handler.updatedLocations.length) {
    return (
      <Box
        sx={{
          flex: 1,
          minHeight: 120,
          display: 'flex',
          alignItems: 'center',
          justifyContent: 'center',
          textAlign: 'center',
          gap: 1,
          color: 'text.secondary',
        }}
      >
        {loading && <CircularProgress size={16} color="inherit" />}
        <Typography variant="body2">
          {loading
            ? 'Loading locations…'
            : 'Choose a route, or pick a location and click Add Location.'}
        </Typography>
      </Box>
    )
  }

  return (
    <Box
      sx={{
        marginTop: '25px',
        maxHeight: '235px',
        overflowY: 'auto',
      }}
    >
      <Table size="small" aria-label="collapsible table">
        <TableHead>
          <TableRow
            sx={{
              '& .MuiTableCell-body': {
                fontSize: '1rem',
                borderRight: '1px solid #e0e0e0',
                lineHeight: 'inherit',
              },
            }}
          >
            <TableCell aria-label="expandable rows"></TableCell>
            <TableCell>
              <Typography fontWeight="bold">Location</Typography>
            </TableCell>
            <CheckboxCell>
              <Typography fontWeight="bold" marginRight="10px">
                Exclude
              </Typography>
            </CheckboxCell>
            <TableCell aria-label="remove location" />
          </TableRow>
        </TableHead>
        <TableBody>{renderCollapsibleRows()}</TableBody>
      </Table>
    </Box>
  )
}

export default SelectedLocationsDisplay
