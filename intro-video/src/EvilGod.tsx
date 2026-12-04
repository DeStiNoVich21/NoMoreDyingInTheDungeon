import {useCurrentFrame} from 'remotion';
import {Art} from './Art';
import timing from './timing.json';
export const EvilGod = () => {
  const frame = useCurrentFrame();
  return <Art panel="god" progress={frame / timing.god} />;
};
