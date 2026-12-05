# Overview selection and pane layers

The viewport uses accepted frame geometry for defect clicks. Visible annotation boxes have an eight DIP minimum hit target.
Every map draws its tile grid from its own viewport. Secondary frames report their layer visibility.
The frame API retains a 64-bit revision through publication.
The Release build passes. All 261 Core and 72 Windows tests pass.
A running WPF probe verifies grid pixels in two maps and confirms that the toggle hides both.
The layer extension contract and broader annotation hit test matrix remain open under ICW-384 and ICW-394.
