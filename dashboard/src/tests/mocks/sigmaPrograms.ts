// jsdom has no WebGL: sigma's rendering programs (and @sigma/node-border, built on them) touch WebGL2RenderingContext
// when the module loads. Tests that render the 2D viewer get inert program classes instead (see jest.config.js).
class MockProgram {}

export const EdgeRectangleProgram = MockProgram;
export const EdgeArrowProgram = MockProgram;
export const NodeCircleProgram = MockProgram;
export const NodePointProgram = MockProgram;
export const createEdgeArrowProgram = () => MockProgram;
export const createNodeBorderProgram = () => MockProgram;
export default MockProgram;
