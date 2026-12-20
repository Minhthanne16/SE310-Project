'use client';

import React, {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useRef,
  useState,
} from 'react';
import { studentTopicService } from '@/features/topics/services/topicApiService';
import {
  loadStudentContext,
  type StudentContextData,
  type StudentContextDeps,
} from './studentContextData';

export type StudentContextState =
  | { status: 'loading'; data: null }
  | { status: 'ready'; data: StudentContextData }
  | { status: 'error'; data: null; message: string };

export interface StudentContextValue {
  state: StudentContextState;
  // Tải lại sau khi ghi danh, hủy, xác nhận lời mời hay gửi đề xuất.
  refresh: () => Promise<void>;
}

const Context = createContext<StudentContextValue | null>(null);

const defaultDeps: StudentContextDeps = {
  listRounds: () => studentTopicService.listRounds(),
  myRegistration: (roundId) => studentTopicService.myRegistration(roundId),
};

export const StudentContextProvider: React.FC<{
  deps?: StudentContextDeps;
  children: React.ReactNode;
}> = ({ deps = defaultDeps, children }) => {
  const [state, setState] = useState<StudentContextState>({
    status: 'loading',
    data: null,
  });
  const requestId = useRef(0);

  const refresh = useCallback(async () => {
    const id = ++requestId.current;
    try {
      const data = await loadStudentContext(deps);
      if (id === requestId.current) setState({ status: 'ready', data });
    } catch (err: unknown) {
      if (id === requestId.current)
        setState({
          status: 'error',
          data: null,
          message:
            err instanceof Error && err.message
              ? err.message
              : 'Không tải được đợt khóa luận.',
        });
    }
  }, [deps]);

  useEffect(() => {
    void refresh();
    return () => {
      requestId.current += 1;
    };
  }, [refresh]);

  const value = useMemo(() => ({ state, refresh }), [state, refresh]);
  return <Context.Provider value={value}>{children}</Context.Provider>;
};

export function useStudentContext(): StudentContextValue {
  const value = useContext(Context);
  if (!value)
    throw new Error('useStudentContext phải nằm trong StudentContextProvider.');
  return value;
}

// Trang dùng chung ngoài khu vực Sinh viên (ví dụ trang đề xuất trong test) không có ngữ cảnh.
export function useOptionalStudentContext(): StudentContextValue | null {
  return useContext(Context);
}
