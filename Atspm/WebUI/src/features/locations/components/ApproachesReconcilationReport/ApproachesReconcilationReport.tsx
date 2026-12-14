import { useLocationStore } from '../editLocation/locationStore'
import { useLocationEditorOptions } from '../editLocation/useLocationEditorOptions'
import { ApproachesReconciliationView, type FoundItemReference } from './ApproachesReconciliationView'
import type { LocationDiscrepancyReport } from './useDiscrepancyStatuses'

export default function ApproachesReconcilationReport({
  categories,
  reference,
}: {
  categories: LocationDiscrepancyReport
  reference?: FoundItemReference
}) {
  const {
    approaches,
    deleteApproach,
    updateApproach,
    deleteDetector,
    reassignDetector,
    transferPermissiveDetectors,
    addApproach,
    addDetector,
    errors,
  } = useLocationStore((state) => ({
    approaches: state.approaches,
    deleteApproach: state.deleteApproach,
    updateApproach: state.updateApproach,
    deleteDetector: state.deleteDetector,
    reassignDetector: state.reassignDetector,
    transferPermissiveDetectors: state.transferPermissiveDetectors,
    addApproach: state.addApproach,
    addDetector: state.addDetector,
    errors: state.errors,
  }))
  const location = useLocationStore((s) => s.location)
  const options = useLocationEditorOptions(location?.locationTypeId)
  return (
    <ApproachesReconciliationView
      errors={errors}
      {...options}
      pedsAre1to1={location?.pedsAre1to1 ?? false}
      locationIdentifier={location?.locationIdentifier}
      categories={categories}
      reference={reference}
      approaches={approaches}
      deleteApproach={deleteApproach}
      updateApproach={updateApproach}
      deleteDetector={deleteDetector}
      reassignDetector={reassignDetector}
      transferPermissiveDetectors={transferPermissiveDetectors}
      addApproach={addApproach}
      addDetector={addDetector}
    />
  )
}
