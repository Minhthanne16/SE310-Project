'use client';

import React, { useEffect } from 'react';
import { useRouter } from 'next/navigation';
import { useStudentContext } from './StudentContextProvider';
import {
  legacyStudentTarget,
  type LegacyStudentKind,
} from './legacyStudentTarget';

// Route Sinh viên đã bỏ (PDR-089): đợi ngữ cảnh Sinh viên rồi chuyển tới trang mới.
// API lỗi thì về trang chủ.
export const StudentLegacyRedirect: React.FC<{ kind: LegacyStudentKind }> = ({
  kind,
}) => {
  const router = useRouter();
  const { state } = useStudentContext();

  useEffect(() => {
    if (state.status === 'loading') return;
    router.replace(
      state.status === 'error'
        ? '/'
        : legacyStudentTarget(kind, {
            currentRoundId: state.data.current?.id ?? null,
            topicId: state.data.topic?.id ?? null,
          }),
    );
  }, [state, kind, router]);

  return (
    <p role="status" className="app-muted">
      Đang chuyển trang…
    </p>
  );
};
